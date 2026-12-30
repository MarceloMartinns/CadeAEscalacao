using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Finance;
using CadeAEscalacao.Application.Forum;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CadeAEscalacao.Api.Tests;

/// <summary>Política de privacidade, exclusão da conta e cópia dos dados.</summary>
public sealed class PersonalDataTests : IDisposable
{
    private const string Password = "senha-de-teste";

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Register_NeedsTheAcceptance_AndRecordsWhenAndWhichVersion()
    {
        var client = new ApiClient(_factory.CreateClient());
        var policy = await client.GetAsync<JsonElement>("/api/privacy");
        Assert.Equal(JsonValueKind.Null, policy.GetProperty("controller").ValueKind);

        var refused = await client.Http.PostAsJsonAsync("/api/auth/register", new { email = "ana@example.com", password = Password, acceptedPrivacy = false });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("aceite a política de privacidade", (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());

        var wrongEmail = await client.Http.PostAsJsonAsync("/api/auth/register", new { email = "ana", password = Password, acceptedPrivacy = true });
        Assert.Equal("E-mail inválido.", (await wrongEmail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());

        await _factory.SignUpAsync("Ana");
        await InDatabaseAsync(async db =>
        {
            var user = await db.Users.SingleAsync();
            Assert.Equal(policy.GetProperty("version").GetString(), user.PrivacyVersion);
            Assert.InRange(user.PrivacyAcceptedAt!.Value, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddMinutes(1));
        });
    }

    [Fact]
    public async Task Delete_NeedsThePassword_AndSignsOut()
    {
        var ana = await _factory.SignUpAsync("Ana");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await DeleteAsync(ana, "outra-senha")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await DeleteAsync(ana, null)).StatusCode);
        Assert.Equal("Ana", (await ana.GetAsync<MeResponse>("/api/me")).Profile!.Nickname);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(ana, Password)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await ana.Http.GetAsync("/api/me")).StatusCode);
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "ana@example.com", password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        // O e-mail fica livre para uma conta nova, que começa do zero.
        await _factory.SignUpAsync("Ana");
    }

    [Fact]
    public async Task Delete_BeforeTheProfileIsComplete_Works()
    {
        var client = new ApiClient(_factory.CreateClient());
        await client.PostAsync("/api/auth/register", new { email = "novo@example.com", password = Password, acceptedPrivacy = true });
        Assert.Contains("novo@example.com", await client.Http.GetStringAsync("/api/me/export"));
        Assert.True((await client.GetAsync<AccountDeletionInfo>("/api/me/deletion")).HasPassword);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(client, Password)).StatusCode);
        await InDatabaseAsync(async db => Assert.Empty(await db.Users.ToListAsync()));
    }

    [Fact]
    public async Task Delete_WithAnotherAccountInTheClub_ThePresidentHandsOverFirst()
    {
        var s = await SetupAsync();
        var info = await s.Ana.GetAsync<AccountDeletionInfo>("/api/me/deletion");
        Assert.Equal(["Clube de teste"], info.ClubsToHandOver);
        var refused = await DeleteAsync(s.Ana, Password);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Contains("Passe a presidência", await refused.Content.ReadAsStringAsync());

        // Sem outra conta, a Ana pode sair, e a tela avisa que o clube fica sem ninguém.
        await DeleteAsync(s.Bia, Password);
        info = await s.Ana.GetAsync<AccountDeletionInfo>("/api/me/deletion");
        Assert.Empty(info.ClubsToHandOver);
        Assert.Equal(["Clube de teste"], info.ClubsLeftAlone);
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(s.Ana, Password)).StatusCode);
    }

    [Fact]
    public async Task Delete_ErasesPersonalData_AndKeepsTheResults()
    {
        var s = await SetupAsync();
        await UseEverythingAsync(s);
        var before = await RankingAsync(s);

        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(s.Bia, Password)).StatusCode);

        // Só sobra a foto da Ana, com a denúncia que a Bia fez, já sem o nome dela.
        Assert.Contains(s.AnaId.ToString(), await ReportOwnersAsync());
        Assert.Single(_factory.Images.Files);
        var after = await RankingAsync(s);
        Assert.Equal(before.Select(l => (l.Points, l.Games)), after.Select(l => (l.Points, l.Games)));
        Assert.Equal("Jogador removido", after.Single(l => l.Id == s.BiaId).Name);
        Assert.DoesNotContain((await s.Ana.GetAsync<ClubDetails>($"/api/clubs/{s.ClubId}")).Members, m => m.Person.Id == s.BiaId);

        var topics = await s.Ana.GetAsync<List<TopicSummary>>($"/api/clubs/{s.ClubId}/topics");
        var topic = await s.Ana.GetAsync<TopicDetails>($"/api/topics/{Assert.Single(topics).Id}");
        Assert.Equal((Topic.RemovedText, "Jogador removido"), (topic.Title, topic.Author.Name));
        Assert.Equal([Topic.RemovedText, "Eu vou"], topic.Comments.Select(c => c.Text));

        // As telas que somam o passado continuam abrindo.
        foreach (var url in new[] { "finance", "bets", "records", "votes", "profiles" })
        {
            Assert.Equal(HttpStatusCode.OK, (await s.Ana.Http.GetAsync($"/api/clubs/{s.ClubId}/{url}")).StatusCode);
        }

        await InDatabaseAsync(async db =>
        {
            Assert.Empty(await db.PushDevices.ToListAsync());
            Assert.Empty(await db.SkillVotes.Where(v => v.TargetId == s.BiaId).ToListAsync());
            Assert.Single(await db.SkillVotes.Where(v => v.VoterId == s.BiaId).ToListAsync());
            Assert.True(await db.LedgerEntries.SingleAsync(e => e.PersonId == s.BiaId) is { Amount: 50, Note: null });
            Assert.True(await db.People.SingleAsync(p => p.Id == s.BiaId) is { Email: null, BirthDate: null, UserId: null, PhotoPath: null });
        });
    }

    [Fact]
    public async Task Export_HasOnlyHerData_InPlainPortuguese()
    {
        var s = await SetupAsync();
        await UseEverythingAsync(s);

        var response = await s.Bia.Http.GetAsync("/api/me/export");
        Assert.Equal("meus-dados.json", response.Content.Headers.ContentDisposition!.FileName);
        var text = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());
        var file = JsonDocument.Parse(text).RootElement;

        Assert.Equal("bia@example.com", file.GetProperty("conta").GetProperty("email").GetString());
        Assert.Equal("20/05/1990", file.GetProperty("cadastro").GetProperty("nascimento").GetString());
        Assert.Equal("Membro", file.GetProperty("clubes")[0].GetProperty("situacao").GetString());
        Assert.True(file.GetProperty("jogos")[0].GetProperty("jogou").GetBoolean());
        Assert.Equal("Churrasco na minha casa", file.GetProperty("resenha").GetProperty("topicos")[0].GetProperty("titulo").GetString());
        Assert.Equal("Pix da Bia", file.GetProperty("pagamentos").GetProperty("lancamentos")[0].GetProperty("anotacao").GetString());
        Assert.Equal(4, file.GetProperty("habilidades").GetProperty("minhasMedias")[0].GetProperty("media").GetDecimal());
        Assert.Equal("Ana", file.GetProperty("habilidades").GetProperty("notasQueDei")[0].GetProperty("jogador").GetString());
        Assert.Equal("Violência", Assert.Single(file.GetProperty("denunciasDeFotosQueFiz").EnumerateArray()).GetProperty("motivo").GetString());
        Assert.Equal(0, file.GetProperty("jogos")[0].GetProperty("assistencias").GetInt32());
        Assert.Contains("Clube de teste", text);
        // Nem os textos nem o e-mail dos outros, nem o hash da senha.
        Assert.DoesNotContain("Eu vou", text);
        Assert.DoesNotContain("ana@example.com", text);
        Assert.DoesNotContain("hash", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PersonalData_NeedsLogin()
    {
        var visitor = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/me/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/me/deletion")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostAsJsonAsync("/api/me/deletion", new { password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/api/privacy")).StatusCode);
    }

    /// <summary>Falhou? Uma tabela nova guarda pessoas: leve-a para a exclusão da conta e o download e só depois acrescente aqui.</summary>
    [Fact]
    public Task EveryTableThatRefersToAPerson_IsCoveredByTheDeletionAndTheExport() => InDatabaseAsync(db =>
    {
        var tables = db.Model.GetEntityTypes().Where(t => t.GetForeignKeys().Any(k => k.PrincipalEntityType.ClrType == typeof(Person)))
            .Select(t => t.GetTableName()).Distinct().Order(StringComparer.Ordinal);
        Assert.Equal(
        [
            "championship_coach_turns", "championship_pairs", "charge_overrides", "club_former_members", "club_invitations", "club_join_requests",
            "club_members", "club_record_marks", "expense_shares", "friendly_entries", "game_entries", "image_reports", "ledger_entries", "push_devices",
            // Os avisos na fila somem sozinhos em até um dia, e sem aparelhos não saem.
            "queued_notifications", "skill_votes",
            "topic_comments", "topic_likes", "topic_votes", "topics", "tournament_entrants", "tournament_organizers", "tournament_players", "tournaments",
            "wagers",
        ], tables);
        return Task.CompletedTask;
    });

    private async Task<string> ReportOwnersAsync()
    {
        var owner = "";
        await InDatabaseAsync(async db =>
        {
            var report = await db.ImageReports.SingleAsync();
            Assert.Null(report.ReporterId);
            owner = $"{report.PersonId}";
        });
        return owner;
    }

    private static Task<HttpResponseMessage> DeleteAsync(ApiClient client, string? password) =>
        client.Http.PostAsJsonAsync("/api/me/deletion", new { password });

    private async Task InDatabaseAsync(Func<AppDbContext, Task> check)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await check(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<List<(Guid Id, string Name, int Points, int Games)>> RankingAsync(Setup s)
    {
        var details = await s.Ana.GetAsync<ChampionshipDetails>($"/api/championships/{s.ChampionshipId}");
        var json = await s.Ana.GetAsync<JsonElement>($"/api/championships/{s.ChampionshipId}/ranking?seasonId={details.Seasons.Single().Id}");
        var lines = json.ValueKind == JsonValueKind.Array ? json : json.GetProperty("lines");
        return [.. lines.EnumerateArray().Select(l => (l.GetProperty("person").GetProperty("id").GetGuid(), l.GetProperty("person").GetProperty("name").GetString()!,
            l.GetProperty("points").GetInt32(), l.GetProperty("games").GetInt32())).OrderBy(l => l.Item1)];
    }

    /// <summary>A Ana preside o clube; a Bia é membro com conta; os outros jogam sem conta.</summary>
    private sealed record Setup(ApiClient Ana, ApiClient Bia, Guid ClubId, Guid ChampionshipId, Guid AnaId, Guid BiaId, List<Guid> Guests);

    private async Task<Setup> SetupAsync()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var anaId = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var clubId = await ana.CreateAsync("/api/clubs", new ClubRequest("Clube de teste", "Teste", ["#166534"], "BR", null, [Modality.Futsal], IsPublic: true));
        await ana.PostAsync($"/api/clubs/{clubId}/invitations", new { personId = biaId });
        await bia.PostAsync($"/api/clubs/{clubId}/invitations/answer", new { accept = true });
        List<Guid> guests = [];
        foreach (var name in new[] { "Davi", "Enzo", "Fabi", "Gabi" })
        {
            guests.Add(await ana.CreateAsync($"/api/clubs/{clubId}/members", new { name }));
        }

        var championshipId = await ana.CreateAsync($"/api/clubs/{clubId}/championships", new CreateChampionshipRequest(
            new ChampionshipRequest("Domingo", Modality.Futsal, 3, DayOfWeek.Sunday, new TimeOnly(9, 0), null, ScoringRule.Default, new(SubstituteOrder.SignUp)),
            new SeasonRequest("Temporada", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 20))));
        await ana.PutAsync($"/api/clubs/{clubId}/regulars", new { personIds = guests.Append(anaId).Append(biaId) });
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = anaId, secondId = biaId });
        return new Setup(ana, bia, clubId, championshipId, anaId, biaId, guests);
    }

    /// <summary>A Bia joga, vota, escreve, paga e põe foto: deixa dados em quase todas as tabelas.</summary>
    private static async Task UseEverythingAsync(Setup s)
    {
        await s.Bia.Http.PutAsync("/api/me/photo", new ByteArrayContent([0xFF, 0xD8, 0xFF]));
        await s.Ana.Http.PutAsync("/api/me/photo", new ByteArrayContent([0xFF, 0xD8, 0xFF]));
        await s.Bia.PostAsync("/api/image-reports", new { personId = s.AnaId, clubId = (Guid?)null, reason = "Violence" });
        await s.Ana.PostAsync("/api/image-reports", new { personId = s.BiaId, clubId = (Guid?)null, reason = "Other" });
        await s.Bia.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/bia", keys = new { p256dh = "chave", auth = "segredo" } });

        var url = $"/api/game-days/{await s.Ana.CreateAsync($"/api/championships/{s.ChampionshipId}/game-days", new { date = "2026-12-13", coachPersonId = s.AnaId, absentPersonIds = Array.Empty<Guid>() })}";
        await s.Ana.PostAsync($"{url}/close");
        var day = await s.Ana.GetAsync<GameDayDetails>(url);
        var others = day.Playing.Select(e => e.Id).Where(id => id != day.CoachEntryId && id != day.PartnerEntryId).ToList();
        await s.Ana.PutAsync($"{url}/sides", new { sideA = others.Take(2), sideB = others.Skip(2) });
        await s.Bia.PutAsync($"{url}/choice", new { side = "A" });
        await s.Ana.PutAsync($"{url}/result", new { scoreA = 5, scoreB = 3 });
        // Outra lista, ainda aberta, com a Bia nela.
        await s.Ana.CreateAsync($"/api/championships/{s.ChampionshipId}/game-days", new { date = "2026-12-20", coachPersonId = s.AnaId, absentPersonIds = Array.Empty<Guid>() });

        var topic = await s.Bia.CreateAsync($"/api/clubs/{s.ClubId}/topics", new { title = "Churrasco na minha casa", body = "Rua das Flores" });
        await s.Bia.PostAsync($"/api/topics/{topic}/comments", new { text = "Levem gelo" });
        await s.Ana.PostAsync($"/api/topics/{topic}/comments", new { text = "Eu vou" });

        var skill = (await s.Ana.GetAsync<ClubDetails>($"/api/clubs/{s.ClubId}")).Skills[0].Id;
        await s.Ana.PutAsync($"/api/clubs/{s.ClubId}/votes/{s.BiaId}", new { scores = new[] { new { skillId = skill, score = 4 } } });
        await s.Bia.PutAsync($"/api/clubs/{s.ClubId}/votes/{s.AnaId}", new { scores = new[] { new { skillId = skill, score = 5 } } });
        await s.Ana.PostAsync($"/api/clubs/{s.ClubId}/finance/entries", new LedgerRequest(s.BiaId, Domain.Finance.LedgerKind.Payment, 50, new DateOnly(2026, 12, 1), "Pix da Bia"));
    }
}
