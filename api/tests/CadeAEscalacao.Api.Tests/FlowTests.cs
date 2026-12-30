using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CadeAEscalacao.Api.Tests;

public sealed class FlowTests : IDisposable
{
    private static readonly ChampionshipRequest ThreeASide = new(
        "Domingo", Modality.Futsal, 3, DayOfWeek.Sunday, new TimeOnly(9, 0), null, ScoringRule.Default, new(SubstituteOrder.SignUp));

    private static readonly CreateChampionshipRequest NewChampionship = new(
        ThreeASide, new SeasonRequest("Temporada 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)));

    private static ClubRequest NewClub(string name) => new(name, name, ["#166534"], "BR", null, Enum.GetValues<Modality>(), IsPublic: true);

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task GameDay_TheCoachManagesTheList_OtherMembersOnlyTheirOwnName()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        // Entrou no clube e já pode jogar; a diretoria só muda o tipo.
        await SetKindAsync(ana, clubId, biaId, "Regular");
        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = new[] { people[5] } });
        var url = $"/api/game-days/{dayId}";
        async Task<GameDayDetails> Seen() => await bia.GetAsync<GameDayDetails>(url);
        Guid EntryOf(GameDayDetails day, Guid personId) => day.Playing.Concat(day.Waiting).Single(e => e.Person?.Id == personId).Id;

        // Bia joga, mas o professor é outro.
        var before = await Seen();
        Assert.False(before.Permissions.CanManageList);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync($"{url}/entries/{EntryOf(before, people[1])}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync($"{url}/entries", new { personIds = new[] { people[5] } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsync($"{url}/hired-goalkeepers", null)).StatusCode);

        await ana.PutAsync($"{url}/coach", new { entryId = EntryOf(before, biaId) });
        Assert.True((await Seen()).Permissions is { CanManageList: true, IsBoard: false });
        (await bia.Http.DeleteAsync($"{url}/entries/{EntryOf(before, people[1])}")).EnsureSuccessStatusCode();
        await bia.PostAsync($"{url}/entries", new { personIds = new[] { people[5] } });
        await bia.PostAsync($"{url}/hired-goalkeepers");
        var after = await Seen();
        Assert.Equal(people[1], Assert.Single(after.Out).Person?.Id);
        Assert.Contains(after.Playing.Concat(after.Waiting), e => e.Person?.Id == people[5]);
        Assert.Contains(after.Playing.Concat(after.Waiting), e => e.Person is null);

        // Cancelar continua sendo só da diretoria; reabrir a lista, não.
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsync($"{url}/cancel", null)).StatusCode);
        await ana.PostAsync($"{url}/close");
        await bia.PostAsync($"{url}/reopen");
        Assert.Equal(GameDayStatus.ListOpen, (await Seen()).Status);
    }

    [Fact]
    public async Task Championship_TeamNamesAndColors_AreOptional_AndReachTheGame()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (_, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var url = $"/api/championships/{championshipId}";
        var settings = (await ana.GetAsync<ChampionshipDetails>(url)).Settings;
        Assert.Equal((new TeamLook(), new TeamLook()), (settings.TeamA!, settings.TeamB!));
        var dayId = await ana.CreateAsync($"{url}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });

        await ana.PutAsync(url, settings with { TeamA = new(" Preto ", "#111111"), TeamB = new(null, "#facc15") });

        var day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.Equal((new TeamLook("Preto", "#111111"), new TeamLook(null, "#FACC15")), (day.TeamA, day.TeamB));
        foreach (var invalid in new[]
        {
            settings with { TeamA = new("Azul"), TeamB = new("azul") },
            settings with { TeamA = new(null, "#111111"), TeamB = new(null, "#111111") },
            settings with { TeamA = new(null, "azul") },
        })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ana.Http.PutAsJsonAsync(url, invalid, ApiFactory.JsonOptions)).StatusCode);
        }

        // Limpar volta ao padrão.
        await ana.PutAsync(url, settings);
        Assert.Equal(new TeamLook(), (await ana.GetAsync<ChampionshipDetails>(url)).Settings.TeamA);
    }

    [Fact]
    public async Task Anonymous_IsRejected_AndWrongPasswordGetsAClearMessage()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/home")).StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "x@example.com", password = "errada" });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Contains("incorretos", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Profile_MissingOrInvalidFields_Return400()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var me = await ana.GetAsync<MeResponse>("/api/me");

        var invalid = await ana.Http.PutAsJsonAsync("/api/me", me.Profile! with { HeightCm = 5 }, ApiFactory.JsonOptions);
        var missing = await ana.Http.PutAsJsonAsync("/api/me", new { firstName = "Ana" });

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("Altura", await invalid.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Profile_WithoutNickname_ShowsTheFullName()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var profile = (await ana.GetAsync<MeResponse>("/api/me")).Profile!;

        await ana.PutAsync("/api/me", profile with { Nickname = " " });

        Assert.Null((await ana.GetAsync<MeResponse>("/api/me")).Profile!.Nickname);
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube"));
        Assert.Equal("Ana Teste", Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{club}")).Members).Person.Name);
    }

    [Fact]
    public async Task Club_KeepsItsProfile_AndOnlyTheBoardEditsIt()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var request = new ClubRequest("Clube Aurora", "Aurora", ["#1D4ED8", "#FFFFFF"], "BR", "Paraná", [Modality.Futsal, Modality.Volleyball], IsPublic: true);
        var url = $"/api/clubs/{await ana.CreateAsync("/api/clubs", request)}";
        await bia.PostAsync($"{url}/join-requests");
        await ana.PostAsync($"{url}/join-requests/{Assert.Single((await ana.GetAsync<ClubDetails>(url)).JoinRequests).Id}/approve");

        var changed = request with { Nickname = "Estrela", Colors = ["#B91C1C"], Region = null };
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync(url, changed, ApiFactory.JsonOptions)).StatusCode);
        await ana.PutAsync(url, changed);

        Assert.Equivalent(changed, (await bia.GetAsync<ClubDetails>(url)).Profile, strict: true);
        Assert.Equivalent(changed, Assert.Single(await bia.GetAsync<List<ClubSummary>>("/api/clubs/search?text=estre")).Profile, strict: true);

        var incomplete = await ana.Http.PostAsJsonAsync("/api/clubs", new { name = "Só o nome" });
        Assert.Equal(HttpStatusCode.BadRequest, incomplete.StatusCode);
        var basketball = await ana.Http.PostAsJsonAsync(
            $"{url}/tournaments", new { name = "Cestinhas", modality = "Basketball", format = "League", scoring = (object?)null, startsOn = "2026-08-01", endsOn = "2026-11-30", doubleRound = false, groupCount = 2, qualifiersPerGroup = 2 }, ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, basketball.StatusCode);
    }

    [Fact]
    public async Task PrivateClub_IsFoundOnlyByItsMembers()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var url = $"/api/clubs/{await ana.CreateAsync("/api/clubs", NewClub("Clube Secreto") with { IsPublic = false })}";

        Assert.Empty(await bia.GetAsync<List<ClubSummary>>("/api/clubs/search?text=secreto"));
        Assert.Single(await ana.GetAsync<List<ClubSummary>>("/api/clubs/search?text=secreto"));

        await ana.PutAsync(url, NewClub("Clube Secreto"));
        Assert.Single(await bia.GetAsync<List<ClubSummary>>("/api/clubs/search?text=secreto"));
    }

    [Fact]
    public async Task Crest_IsSetReplacedAndRemoved_OnlyByTheBoard()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1];
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var url = $"/api/clubs/{await ana.CreateAsync("/api/clubs", NewClub("Clube"))}";
        async Task<string?> CrestAsync() => (await ana.GetAsync<ClubDetails>(url)).CrestUrl;
        Task<HttpResponseMessage> SendAsync(ApiClient who, byte[] image) => who.Http.PutAsync($"{url}/crest", new ByteArrayContent(image));

        Assert.Null(await CrestAsync());
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(bia, png)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync($"{url}/crest")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(ana, "<svg/>"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync(ana, [.. png, .. new byte[UploadedImage.MaxBytes]])).StatusCode);
        Assert.Empty(_factory.Images.Files);

        Assert.True((await SendAsync(ana, png)).IsSuccessStatusCode);
        var first = await CrestAsync();
        Assert.Equal(first, _factory.Images.UrlOf(Assert.Single(_factory.Images.Files).Key));
        Assert.StartsWith($"clubs/{url.Split('/')[^1]}/", _factory.Images.Files.Keys.Single());
        Assert.Equal(first, Assert.Single(await ana.GetAsync<List<ClubSummary>>("/api/clubs")).CrestUrl);

        // Editar os dados não mexe no escudo; trocar apaga o anterior.
        await ana.PutAsync(url, NewClub("Outro nome"));
        Assert.Equal(first, await CrestAsync());
        Assert.True((await SendAsync(ana, png)).IsSuccessStatusCode);
        Assert.NotEqual(first, await CrestAsync());
        Assert.Single(_factory.Images.Files);

        await ana.DeleteAsync($"{url}/crest");
        Assert.Null(await CrestAsync());
        Assert.Empty(_factory.Images.Files);

        Assert.True((await SendAsync(ana, png)).IsSuccessStatusCode);
        await ana.DeleteAsync(url);
        Assert.Empty(_factory.Images.Files);
    }

    [Fact]
    public async Task Photo_BelongsToTheAccount_AndAppearsToTheClub()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0];
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var club = $"/api/clubs/{await ana.CreateAsync("/api/clubs", NewClub("Clube"))}";
        async Task<string?> PhotoAsync() => (await ana.GetAsync<MeResponse>("/api/me")).PhotoUrl;
        Task<HttpResponseMessage> SendAsync(byte[] image) => ana.Http.PutAsync("/api/me/photo", new ByteArrayContent(image));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await SendAsync("texto"u8.ToArray())).StatusCode);
        Assert.Null(await PhotoAsync());

        Assert.True((await SendAsync(jpeg)).IsSuccessStatusCode);
        var first = await PhotoAsync();
        Assert.Matches("^users/[0-9a-f-]{36}/[0-9a-f]{32}[.]jpg$", Assert.Single(_factory.Images.Files).Key);
        Assert.Equal(first, Assert.Single((await ana.GetAsync<ClubDetails>(club)).Members).Person.PhotoUrl);
        Assert.Null((await bia.GetAsync<MeResponse>("/api/me")).PhotoUrl);

        Assert.True((await SendAsync(jpeg)).IsSuccessStatusCode);
        Assert.NotEqual(first, await PhotoAsync());
        Assert.Single(_factory.Images.Files);

        await ana.DeleteAsync("/api/me/photo");
        Assert.Null(await PhotoAsync());
        Assert.Empty(_factory.Images.Files);
    }

    [Fact]
    public async Task Photo_BeforeTheProfileIsComplete_IsRefused()
    {
        var client = new ApiClient(_factory.CreateClient());
        await client.PostAsync("/api/auth/register", new { email = "novo@example.com", password = "senha-de-teste", acceptedPrivacy = true });

        Assert.Equal(HttpStatusCode.Forbidden, (await client.Http.PutAsync("/api/me/photo", new ByteArrayContent([0xFF, 0xD8, 0xFF]))).StatusCode);
        Assert.Empty(_factory.Images.Files);
    }

    [Fact]
    public async Task Championship_StartsWithADatedSeason_ThatCanBeEdited()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube"));
        var url = $"/api/championships/{await ana.CreateAsync($"/api/clubs/{club}/championships", NewChampionship)}";
        var season = Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Seasons);
        Assert.Equal((new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)), (season.StartsOn, season.EndsOn));

        await ana.PutAsync($"{url}/seasons/{season.Id}", new SeasonRequest("1º semestre", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30)));

        Assert.Equal(
            new SeasonDto(season.Id, "1º semestre", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30), RankingRule.Default, HasStarted: true),
            Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Seasons));
    }

    [Fact]
    public async Task Season_RankingRule_IsSavedBeforeItStarts_AndLockedAfter()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube"));
        var url = $"/api/championships/{await ana.CreateAsync($"/api/clubs/{club}/championships", NewChampionship)}";
        var started = Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Seasons);
        var rule = new RankingRule([RankingCriterion.Performance, RankingCriterion.Wins], 8);

        var locked = await ana.Http.PutAsJsonAsync(
            $"{url}/seasons/{started.Id}", new SeasonRequest(started.Name, started.StartsOn, started.EndsOn, rule), ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, locked.StatusCode);
        Assert.Contains("já começou", await locked.Content.ReadAsStringAsync());

        var next = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(2);
        await ana.PostAsync($"{url}/seasons", new SeasonRequest("Próxima", next, next.AddDays(90), rule));
        async Task<SeasonDto> Next() => (await ana.GetAsync<ChampionshipDetails>(url)).Seasons.Single(s => s.StartsOn == next);
        var season = await Next();
        Assert.Equal((rule, false), (season.Ranking, season.HasStarted));

        await ana.PutAsync($"{url}/seasons/{season.Id}", new SeasonRequest("Próxima", next, next.AddDays(90), RankingRule.Default));
        Assert.Equal(RankingRule.Default, (await Next()).Ranking);
    }

    [Fact]
    public async Task GameDay_FromTheListToTheRanking()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var me = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = me, secondId = people[1] });
        var substitute = await ana.CreateAsync($"/api/clubs/{clubId}/members", new { name = "Suplente", kind = "FixedSubstitute" });

        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = new[] { people[5] } });
        await ana.PostAsync($"/api/game-days/{dayId}/entries", new { personIds = new[] { substitute } });
        var day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.Equal(6, day.Playing.Count);
        Assert.Contains(day.Playing, e => e.Person!.Id == substitute);
        Assert.Equal(people[5], Assert.Single(day.Out).Person!.Id);

        await ana.PostAsync($"/api/game-days/{dayId}/close");
        day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.Equal(me, day.Playing.Single(e => e.Id == day.CoachEntryId).Person!.Id);
        Assert.Equal(people[1], day.Playing.Single(e => e.Id == day.PartnerEntryId).Person!.Id);
        Assert.Equal(HomeGameAction.AssignSides, Assert.Single((await ana.GetAsync<HomeResponse>("/api/home")).Games).Action);

        var others = day.Playing.Select(e => e.Id).Where(id => id != day.CoachEntryId && id != day.PartnerEntryId).ToList();
        await ana.PutAsync($"/api/game-days/{dayId}/sides", new { sideA = others.Take(2), sideB = others.Skip(2) });
        await ana.PutAsync($"/api/game-days/{dayId}/choice", new { side = "B" });
        await ana.PutAsync($"/api/game-days/{dayId}/result", new { scoreA = 5, scoreB = 3, stats = new[] { new { playerId = day.CoachEntryId, goals = 4, assists = 1, yellowCards = 1, redCards = 0 } } });
        var played = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.Equal(day.CoachEntryId, Assert.Single(played.Playing, e => e is { Goals: 4, Assists: 1, YellowCards: 1, RedCards: 0 }).Id);
        // Só aparece quem tem alguma marca, e a temporada filtra.
        var stats = Assert.Single(await ana.GetAsync<List<PlayerStatsRow>>($"/api/championships/{championshipId}/stats"));
        Assert.Equal((me, 1, 4, 1, 1, 0), (stats.Person.Id, stats.Games, stats.Goals, stats.Assists, stats.YellowCards, stats.RedCards));
        Assert.Equal(HttpStatusCode.NotFound, (await ana.Http.GetAsync($"/api/championships/{championshipId}/stats?seasonId={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await _factory.SignUpAsync("Zilda")).Http.GetAsync($"/api/championships/{championshipId}/stats")).StatusCode);

        var ranking = await ana.GetAsync<List<RankingRow>>($"/api/championships/{championshipId}/ranking");
        Assert.Equal(6, ranking.Count);
        // A dupla escolheu o B, então quem escalou ficou no A e venceu.
        Assert.Equal((3, 2), (ranking.Single(r => r.Person.Id == me).Points, ranking.Single(r => r.Person.Id == me).Difference));
        Assert.Equal(0, ranking.Single(r => r.Person.Id == people[1]).Points);
        Assert.True(ranking.Single(r => r.Person.Id == substitute).IsSubstitute);

        var history = await ana.GetAsync<ChampionshipHistory>($"/api/championships/{championshipId}/history");
        Assert.Equal(dayId, Assert.Single(history.Games).Id);
        Assert.Equal(ranking.Select(r => r.Person.Id), history.Rows.Select(r => r.Person.Id));
        Assert.Equal(3, history.Rows.Single(r => r.Person.Id == me).Results[dayId]);
        Assert.Equal(0, history.Rows.Single(r => r.Person.Id == people[1]).Results[dayId]);
        Assert.DoesNotContain(history.Rows, r => r.Person.Id == people[5]);
        Assert.Equal(me, (await ana.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).Rotation[^1]);
    }

    [Fact]
    public async Task GameDay_SeveralNamesAtOnce_AndOnlyThePresidentDeletes()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days",
            new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = new[] { people[3], people[4], people[5] } });
        var url = $"/api/game-days/{dayId}";

        // Um nome repetido recusa o pedido inteiro.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await ana.Http.PostAsJsonAsync($"{url}/entries", new { personIds = new[] { people[3], people[0] } })).StatusCode);
        Assert.Equal(3, (await ana.GetAsync<GameDayDetails>(url)).Playing.Count);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await bia.Http.PostAsJsonAsync($"{url}/entries", new { personIds = new[] { people[3], people[4] } })).StatusCode);

        await ana.PostAsync($"{url}/entries", new { personIds = new[] { people[4], people[3] } });
        Assert.Equal(5, (await ana.GetAsync<GameDayDetails>(url)).Playing.Count);

        // Só a diretoria muda a data, e não para o dia de outro jogo.
        var otherId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2026-12-13", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"{url}/date", new { date = "2026-12-27" })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ana.Http.PutAsJsonAsync($"{url}/date", new { date = "2026-12-13" })).StatusCode);
        await ana.PutAsync($"{url}/date", new { date = "2026-12-20" });
        await ana.PutAsync($"{url}/date", new { date = "2026-12-27" });
        var moved = await ana.GetAsync<GameDayDetails>(url);
        Assert.Equal((new DateOnly(2026, 12, 27), 5), (moved.Date, moved.Playing.Count));
        await ana.DeleteAsync($"/api/game-days/{otherId}");

        // Nem o vice exclui.
        await ana.PutAsync($"/api/clubs/{clubId}/members/{biaId}/vice-president", new { isVicePresident = true });
        Assert.False((await bia.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).IsPresident);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync(url)).StatusCode);

        await ana.DeleteAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, (await ana.Http.GetAsync(url)).StatusCode);
        Assert.Empty(await ana.GetAsync<List<GameDaySummary>>($"/api/championships/{championshipId}/game-days"));
    }

    [Fact]
    public async Task JoinRequest_LinkedToAnExistingPlayer_InheritsTheHistory()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = people[0], secondId = people[1] });
        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        Assert.Equal("JoinRequest", Assert.Single((await ana.GetAsync<HomeResponse>("/api/home")).Alerts).Kind);

        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve", new { existingPersonId = people[1] });

        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var championship = await bia.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}");
        Assert.Equal(people[0], championship.Players.Single(p => p.Person.Id == biaId).PartnerId);
        Assert.DoesNotContain(championship.Players, p => p.Person.Id == people[1]);
        Assert.True(Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Games).IsOnTheList);
        Assert.Equal(6, (await bia.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).Members.Count);

        // A dupla só é trocada pela diretoria ou pelo professor do jogo, e o professor só pela diretoria.
        var day = await bia.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        var other = new { entryId = day.Playing.Single(e => e.Person!.Id == people[2]).Id };
        Assert.Equal(biaId, day.Playing.Single(e => e.Id == day.PartnerEntryId).Person!.Id);
        Assert.False(day.Permissions.CanSetPartner);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"/api/game-days/{dayId}/partner", other)).StatusCode);
        await ana.PutAsync($"/api/game-days/{dayId}/coach", new { entryId = day.PartnerEntryId });
        await bia.PutAsync($"/api/game-days/{dayId}/partner", other);
        day = await bia.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.True(day.Permissions.CanSetPartner);
        Assert.Equal(other.entryId, day.PartnerEntryId);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"/api/game-days/{dayId}/coach", other)).StatusCode);

        // O professor monta os times com a lista aberta, que se fecha, e ainda edita depois da escolha da dupla.
        var others = day.Playing.Where(e => e.Id != day.CoachEntryId && e.Id != day.PartnerEntryId).Select(e => e.Id).ToList();
        Assert.True(day.Permissions.CanAssignSides);
        await bia.PutAsync($"/api/game-days/{dayId}/sides", new { sideA = others.Take(2), sideB = others.Skip(2) });
        await ana.PutAsync($"/api/game-days/{dayId}/choice", new { side = "A" });
        await bia.PutAsync($"/api/game-days/{dayId}/sides", new { sideA = others.Skip(2), sideB = others.Take(2) });
        day = await bia.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        Assert.Equal((GameDayStatus.LineupReady, Side.B), (day.Status, day.Playing.Single(e => e.Id == others[0]).Side));

        // Fora da temporada não abre jogo.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ana.Http.PostAsJsonAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2027-01-03", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() })).StatusCode);
    }

    [Fact]
    public async Task Permissions_MembersVicePresidentsAndPresident()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 4);
        await ana.PutAsync(
            $"/api/clubs/{clubId}/members/{people[1]}", new { kind = "Regular", positions = new[] { new { modality = "Futsal", position = "Goalkeeper" } }, rating = 4 });
        Assert.Equal(new(Modality.Futsal, Position.Goalkeeper), Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).Members.Single(m => m.Person.Id == people[1]).Positions));
        var bia = await _factory.SignUpAsync("Bia");

        // De fora do clube não vê nada.
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.GetAsync($"/api/championships/{championshipId}")).StatusCode);

        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = (await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests[0];
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;

        // Membro vê, mas não administra nem vê a nota da diretoria.
        var seen = await bia.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}");
        Assert.All(seen.Players, p => Assert.Null(p.Rating));
        Assert.All((await bia.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).Members, m => Assert.Null(m.Rating));
        Assert.Equal(4, (await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).Members.Single(m => m.Person.Id == people[1]).Rating);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"/api/clubs/{clubId}/regulars", new { personIds = new[] { biaId } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync(
            $"/api/clubs/{clubId}/members/{biaId}", new { kind = "Regular", positions = Array.Empty<string>(), rating = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync($"/api/clubs/{clubId}/members", new { name = "X" })).StatusCode);

        // Vice administra, mas não mexe no poder.
        await ana.PutAsync($"/api/clubs/{clubId}/members/{biaId}/vice-president", new { isVicePresident = true });
        await bia.CreateAsync($"/api/clubs/{clubId}/members", new { name = "Novo" });
        // A lista de vices também é só do presidente.
        var list = await bia.Http.PutAsJsonAsync($"/api/clubs/{clubId}/vice-presidents", new { personIds = new[] { biaId, people[1] } });
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        await ana.PutAsync($"/api/clubs/{clubId}/vice-presidents", new { personIds = new[] { biaId, people[1] } });
        var members = (await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).Members;
        Assert.Equivalent(new[] { biaId, people[1] }, members.Where(m => m.Role == ClubRole.VicePresident).Select(m => m.Person.Id), strict: true);
        await ana.PutAsync($"/api/clubs/{clubId}/vice-presidents", new { personIds = new[] { biaId } });

        var elect = await bia.Http.PutAsJsonAsync($"/api/clubs/{clubId}/members/{people[1]}/vice-president", new { isVicePresident = true });
        Assert.Equal(HttpStatusCode.Forbidden, elect.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync($"/api/clubs/{clubId}")).StatusCode);

        // O presidente passa a presidência e vira vice.
        await ana.PutAsync($"/api/clubs/{clubId}/president", new { personId = biaId });
        Assert.Equal(ClubRole.President, (await bia.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).MyRole);
        await bia.DeleteAsync($"/api/clubs/{clubId}");
        Assert.Empty(await bia.GetAsync<List<ClubSummary>>("/api/clubs"));
    }

    [Fact]
    public async Task SkillVotes_ShowTheAverageAndOnlyMyOwnScore()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, _, people) = await CreateChampionshipAsync(ana, regulars: 3);
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var club = await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}");
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{club.JoinRequests[0].Id}/approve");
        var skillId = club.Skills[0].Id;

        await ana.PutAsync($"/api/clubs/{clubId}/votes/{people[1]}", new { scores = new[] { new { skillId, score = 5 } } });
        await ana.PutAsync($"/api/clubs/{clubId}/votes/{people[1]}", new { scores = new[] { new { skillId, score = 4 } } });
        await bia.PutAsync($"/api/clubs/{clubId}/votes/{people[1]}", new { scores = new[] { new { skillId, score = 1 } } });

        var skill = (await bia.GetAsync<List<PersonSkills>>($"/api/clubs/{clubId}/votes"))
            .Single(p => p.Person.Id == people[1]).Skills.Single(s => s.SkillId == skillId);
        Assert.Equal(new SkillAverage(skillId, 2.5m, 2, 1), skill);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenGame_RegularAgain_EntersTheListAndIsThePartnerAgain(bool leavesTheClub)
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, 6);
        var url = $"/api/championships/{championshipId}";
        var bia = await _factory.SignUpAsync("Bia");
        var biaId = await JoinAsync(ana, bia, clubId);
        await SetKindAsync(ana, clubId, biaId, "Regular");
        await ana.PostAsync($"{url}/pairs", new { firstId = people[0], secondId = biaId });
        if (leavesTheClub)
        {
            await ana.DeleteAsync($"/api/clubs/{clubId}/members/{biaId}");
        }
        else
        {
            await SetKindAsync(ana, clubId, biaId, "OccasionalSubstitute");
        }

        var dayId = await ana.CreateAsync($"{url}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = new[] { people[5] } });

        if (leavesTheClub)
        {
            // Sair do clube desfaz a dupla.
            await JoinAsync(ana, bia, clubId);
            await ana.PostAsync($"{url}/pairs", new { firstId = people[0], secondId = biaId });
        }
        else
        {
            await SetKindAsync(ana, clubId, biaId, "Regular");
        }

        var day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        var back = Assert.Single(day.Playing, e => e.Person?.Id == biaId);
        Assert.Equal(back.Id, day.PartnerEntryId);
        // Quem avisou que não vai continua fora.
        Assert.Equal(people[5], Assert.Single(day.Out).Person!.Id);
    }

    private static readonly DateTimeOffset NextWeek = DateTimeOffset.UtcNow.AddDays(7);

    private static FriendlyRequest NewFriendly(Guid? opponentClubId = null, string? opponentName = null, int? maxPlayers = null, DateTimeOffset? playsAt = null) =>
        new(opponentClubId, opponentName, Modality.Volleyball, playsAt ?? NextWeek, "Quadra 2", maxPlayers);

    /// <summary>Entra no clube pelo pedido aprovado e devolve o id da pessoa.</summary>
    private static async Task<Guid> JoinAsync(ApiClient board, ApiClient person, Guid clubId)
    {
        await person.PostAsync($"/api/clubs/{clubId}/join-requests");
        var me = (await person.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var request = (await board.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests.Single(r => r.Person.Id == me);
        await board.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        return me;
    }

    [Fact]
    public async Task Friendly_MembersAreToldAtHome_AndTakeTheSpotsInOrder()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        var bia = await _factory.SignUpAsync("Bia");
        var biaId = await JoinAsync(ana, bia, club);
        var guest = await ana.CreateAsync($"/api/clubs/{club}/members", new { name = "Sem Conta" });
        var url = $"/api/clubs/{club}/friendlies";
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync(url, NewFriendly(opponentName: "Bairro"), ApiFactory.JsonOptions)).StatusCode);

        var id = await ana.CreateAsync(url, NewFriendly(opponentName: "Bairro", maxPlayers: 1));
        async Task<HomeFriendly> AtHome(ApiClient who) => Assert.Single((await who.GetAsync<HomeResponse>("/api/home")).Friendlies);
        async Task<FriendlyDto> Seen() => Assert.Single(await bia.GetAsync<List<FriendlyDto>>(url));
        Assert.True(await AtHome(bia) is { IsGoing: null, OpponentName: "Bairro", Modality: Modality.Volleyball, GoingCount: 0 });

        await bia.PutAsync($"{url}/{id}/attendance", new { isGoing = true });
        await ana.PutAsync($"{url}/{id}/attendance", new { isGoing = true });
        Assert.True(await AtHome(bia) is { IsGoing: true, IsWaiting: false });
        Assert.True(await AtHome(ana) is { IsGoing: true, IsWaiting: true, GoingCount: 1 });

        // Membro só responde por si; a diretoria, por qualquer um.
        var others = await bia.Http.PutAsJsonAsync($"{url}/{id}/attendance", new { isGoing = true, personIds = new[] { guest } });
        Assert.Equal(HttpStatusCode.Forbidden, others.StatusCode);
        await ana.PutAsync($"{url}/{id}/attendance", new { isGoing = true, personIds = new[] { guest } });
        await bia.PutAsync($"{url}/{id}/attendance", new { isGoing = false });
        var list = await Seen();
        Assert.Equal(["Ana"], list.Going.Select(p => p.Name));
        Assert.Equal([guest], list.Waiting.Select(p => p.Id));
        Assert.Equal([biaId], list.NotGoing.Select(p => p.Id));

        await ana.PutAsync($"/api/friendlies/{id}", NewFriendly(opponentName: "Bairro Novo"));
        Assert.True(await Seen() is { OpponentName: "Bairro Novo", MaxPlayers: null, Going.Count: 2, Waiting.Count: 0, CanManage: false });

        await ana.PutAsync($"/api/friendlies/{id}/result", new { score = 3, opponentScore = 1 });
        Assert.True(await Seen() is { Status: FriendlyStatus.Finished, Score: 3, CanAttend: false });
        Assert.Empty((await bia.GetAsync<HomeResponse>("/api/home")).Friendlies);
    }

    [Fact]
    public async Task Friendly_AfterItStarts_OnlyTheBoardChangesTheList()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        var bia = await _factory.SignUpAsync("Bia");
        var biaId = await JoinAsync(ana, bia, club);
        var url = $"/api/clubs/{club}/friendlies";
        var id = await ana.CreateAsync(url, NewFriendly(opponentName: "Bairro", playsAt: DateTimeOffset.UtcNow.AddHours(-1)));

        Assert.Empty((await bia.GetAsync<HomeResponse>("/api/home")).Friendlies);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await bia.Http.PutAsJsonAsync($"{url}/{id}/attendance", new { isGoing = true })).StatusCode);
        await ana.PutAsync($"{url}/{id}/attendance", new { isGoing = true, personIds = new[] { biaId } });
        Assert.Equal(biaId, Assert.Single(Assert.Single(await bia.GetAsync<List<FriendlyDto>>(url)).Going).Id);
    }

    [Fact]
    public async Task Friendly_AgainstARegisteredClub_IsAcceptedThere_AndEachClubHasItsList()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var home = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        var bia = await _factory.SignUpAsync("Bia");
        var away = await bia.CreateAsync("/api/clubs", NewClub("Clube da Bia"));
        var hidden = await bia.CreateAsync("/api/clubs", NewClub("Clube Privado") with { IsPublic = false });
        var refused = await ana.Http.PostAsJsonAsync($"/api/clubs/{home}/friendlies", NewFriendly(hidden), ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);

        var id = await ana.CreateAsync($"/api/clubs/{home}/friendlies", NewFriendly(away));
        var biaHome = await bia.GetAsync<HomeResponse>("/api/home");
        Assert.Equal(("FriendlyInvitation", away), (Assert.Single(biaHome.Alerts).Kind, biaHome.Alerts[0].ClubId));
        Assert.Empty(biaHome.Friendlies);
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.Http.PostAsJsonAsync($"/api/friendlies/{id}/answer", new { accept = true })).StatusCode);

        await bia.PostAsync($"/api/friendlies/{id}/answer", new { accept = true });
        Assert.Equal("Clube da Ana", Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Friendlies).OpponentName);
        await bia.PutAsync($"/api/clubs/{away}/friendlies/{id}/attendance", new { isGoing = true });
        await ana.PutAsync($"/api/friendlies/{id}/result", new { score = 3, opponentScore = 0 });

        // Cada clube vê a própria lista e o próprio placar primeiro.
        var fromHome = Assert.Single(await ana.GetAsync<List<FriendlyDto>>($"/api/clubs/{home}/friendlies"));
        var fromAway = Assert.Single(await bia.GetAsync<List<FriendlyDto>>($"/api/clubs/{away}/friendlies"));
        Assert.Equal((3, 0, 0), (fromHome.Score, fromHome.OpponentScore, fromHome.Going.Count));
        Assert.Equal((0, 3, 1), (fromAway.Score, fromAway.OpponentScore, fromAway.Going.Count));
        Assert.False(fromAway.CanManage);
    }

    [Fact]
    public async Task Invitation_FindsByEmailOrNickname_AndThePersonAnswersAtHome()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana") with { IsPublic = false });
        var bia = await _factory.SignUpAsync("Bia");
        var caio = await _factory.SignUpAsync("Caio");
        await ana.CreateAsync($"/api/clubs/{club}/members", new { name = "Bianca Sem Conta" });
        async Task<string[]> Search(string text) =>
            [.. (await ana.GetAsync<List<PersonDto>>($"/api/clubs/{club}/people?text={Uri.EscapeDataString(text)}")).Select(p => p.Name)];

        // O e-mail só vale inteiro; quem não tem conta e quem já é do clube não aparecem.
        Assert.Equal(["Bia"], await Search("BIA@example.com"));
        Assert.Empty(await Search("bia@exam"));
        Assert.Equal(["Bia"], await Search("bi"));
        Assert.Empty(await Search("ana"));
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.GetAsync($"/api/clubs/{club}/people?text=caio")).StatusCode);

        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var caioId = (await caio.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        await ana.PostAsync($"/api/clubs/{club}/invitations", new { personId = biaId });
        await ana.PostAsync($"/api/clubs/{club}/invitations", new { personId = caioId });
        Assert.Empty(await Search("bia"));
        Assert.Equal(["Bia", "Caio"], (await ana.GetAsync<ClubDetails>($"/api/clubs/{club}")).Invitations.Select(i => i.Person.Name));

        var alert = Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Alerts);
        Assert.Equal(("ClubInvitation", club, "Clube da Ana"), (alert.Kind, alert.ClubId!.Value, alert.Title));
        await bia.PostAsync($"/api/clubs/{club}/invitations/answer", new { accept = true });
        await caio.PostAsync($"/api/clubs/{club}/invitations/answer", new { accept = false });

        var details = await ana.GetAsync<ClubDetails>($"/api/clubs/{club}");
        Assert.Contains(details.Members, m => m.Person.Id == biaId);
        Assert.DoesNotContain(details.Members, m => m.Person.Id == caioId);
        Assert.Empty(details.Invitations);
        Assert.Empty((await caio.GetAsync<HomeResponse>("/api/home")).Alerts);
        var again = await caio.Http.PostAsJsonAsync($"/api/clubs/{club}/invitations/answer", new { accept = true });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
    }

    [Fact]
    public async Task JoiningTheClub_EntersItsChampionships_AndLeavingByMistakeComesBackAsBefore()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, _) = await CreateChampionshipAsync(ana, regulars: 2);
        var bia = await _factory.SignUpAsync("Bia");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        await ana.PostAsync($"/api/clubs/{clubId}/invitations", new { personId = biaId });
        await bia.PostAsync($"/api/clubs/{clubId}/invitations/answer", new { accept = true });
        var url = $"/api/championships/{championshipId}";
        var joined = Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Players, p => p.Person.Id == biaId);
        Assert.Equal(PlayerKind.OccasionalSubstitute, joined.Kind);
        // Quem tem conta escolhe as próprias posições, e a diretoria não muda.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ana.Http.PutAsJsonAsync(
            $"/api/clubs/{clubId}/members/{biaId}", new { kind = "Regular", positions = Array.Empty<object>(), rating = 4 })).StatusCode);
        await ana.PutAsync($"/api/clubs/{clubId}/members/{biaId}", new { kind = "Regular", positions = (object?)null, rating = 4 });
        SportPosition keeper = new(Modality.Futsal, Position.Goalkeeper), libero = new(Modality.Volleyball, Position.Libero);
        var profile = (await bia.GetAsync<MeResponse>("/api/me")).Profile!;
        await bia.PutAsync("/api/me", profile with { Modalities = [Modality.Futsal, Modality.Volleyball], Positions = [keeper, libero] });
        Assert.Equal([keeper, libero], (await bia.GetAsync<MeResponse>("/api/me")).Profile!.Positions);

        await bia.DeleteAsync($"/api/clubs/{clubId}/members/{biaId}");
        Assert.DoesNotContain((await ana.GetAsync<ChampionshipDetails>(url)).Players, p => p.Person.Id == biaId);

        // Volta pelo pedido de entrada, aprovado pela diretoria.
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");

        var back = Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Players, p => p.Person.Id == biaId);
        Assert.Equal((PlayerKind.Regular, 4), (back.Kind, back.Rating));
        // No campeonato de futsal só aparece a posição do futsal.
        Assert.Equal([keeper], back.Positions);
        Assert.Equal([keeper], (await ana.GetAsync<SeasonProfiles>($"{url}/profiles")).Players.Single(p => p.Person.Id == biaId).Positions);
        Assert.Contains((await bia.GetAsync<HomeResponse>("/api/home")).Championships, c => c.Id == championshipId);
    }

    [Fact]
    public async Task Notifications_DevicesAndPreferences_BelongToEachPerson()
    {
        var bia = await _factory.SignUpAsync("Bia");
        var settings = await bia.GetAsync<NotificationSettings>("/api/notifications");
        Assert.Equal("chave-publica-de-teste", settings.PublicKey);
        Assert.All(settings.Preferences, p => Assert.True(p.Enabled));

        await bia.PutAsync($"/api/notifications/preferences/{NotificationKind.VotingOpened}", new { enabled = false });
        Assert.False((await bia.GetAsync<NotificationSettings>("/api/notifications")).Preferences.Single(p => p.Kind == NotificationKind.VotingOpened).Enabled);

        // O mesmo formato que o navegador entrega, com o campo que a API não usa.
        await bia.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/bia", expirationTime = (long?)null, keys = new { p256dh = "chave", auth = "segredo" } });
        var insecure = await bia.Http.PutAsJsonAsync("/api/notifications/devices", new { endpoint = "http://push.example.com/x", keys = new { p256dh = "chave", auth = "segredo" } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, insecure.StatusCode);

        // Outra pessoa não tira o aparelho de quem não é ela; no mesmo navegador, quem entra passa a receber.
        var caio = await _factory.SignUpAsync("Caio");
        await caio.PostAsync("/api/notifications/devices/remove", new { endpoint = "https://push.example.com/bia" });
        var device = await Db(db => db.PushDevices.SingleAsync());
        Assert.Equal((await bia.GetAsync<MeResponse>("/api/me")).PersonId, device.PersonId);
        await caio.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/bia", keys = new { p256dh = "nova", auth = "outro" } });
        Assert.Equal((await caio.GetAsync<MeResponse>("/api/me")).PersonId, (await Db(db => db.PushDevices.SingleAsync())).PersonId);

        await caio.PostAsync("/api/notifications/devices/remove", new { endpoint = "https://push.example.com/bia" });
        Assert.Equal(0, await Db(db => db.PushDevices.CountAsync()));
    }

    [Fact]
    public async Task Notifications_GameListOpened_GoesToTheMembersWhoWantIt_ButNotToWhoOpened()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 2);
        await JoinWithDeviceAsync(ana, clubId, "Bia");
        var (caio, _) = await JoinWithDeviceAsync(ana, clubId, "Caio");
        await ana.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/ana", keys = new { p256dh = "chave", auth = "segredo" } });
        await caio.PutAsync($"/api/notifications/preferences/{NotificationKind.GameListOpened}", new { enabled = false });

        var dayId = await ana.CreateAsync($"/api/championships/{championshipId}/game-days", new { date = "2026-12-27", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        await _factory.DeliverAsync();

        var sent = Assert.Single(_factory.Push.Sent);
        Assert.Equal(("https://push.example.com/bia", "Lista aberta: Domingo"), (sent.Endpoint, sent.Title));
        Assert.Equal("Jogo de domingo, 27/12. Ponha seu nome na lista.", sent.Body);
        Assert.Equal($"/jogos/{dayId}", sent.Url);
    }

    [Fact]
    public async Task Notifications_VotingOpensOnlyOnce_ForWhoPlayed()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 5);
        var (_, biaId) = await JoinWithDeviceAsync(ana, clubId, "Bia");
        var (_, caioId) = await JoinWithDeviceAsync(ana, clubId, "Caio");
        await SetKindAsync(ana, clubId, biaId, "Regular");
        await ana.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/ana", keys = new { p256dh = "chave", auth = "segredo" } });
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = people[0], secondId = people[1] });
        var dayId = await ana.CreateAsync($"/api/championships/{championshipId}/game-days", new { date = "2026-12-27", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        await ana.PostAsync($"/api/game-days/{dayId}/close");
        var day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        var others = day.Playing.Select(e => e.Id).Where(id => id != day.CoachEntryId && id != day.PartnerEntryId).ToList();
        await ana.PutAsync($"/api/game-days/{dayId}/sides", new { sideA = others.Take(2), sideB = others.Skip(2) });
        await ana.PutAsync($"/api/game-days/{dayId}/choice", new { side = "B" });
        await _factory.DeliverAsync();
        _factory.Push.Clear();

        await ana.PutAsync($"/api/game-days/{dayId}/result", new { scoreA = 5, scoreB = 3 });
        // Corrigir o placar não avisa de novo.
        await ana.PutAsync($"/api/game-days/{dayId}/result", new { scoreA = 5, scoreB = 4 });

        // O Caio é do clube, mas não jogou; a Ana lançou o placar.
        Assert.DoesNotContain(day.Playing, e => e.Person?.Id == caioId);
        await _factory.DeliverAsync();
        var sent = Assert.Single(_factory.Push.Sent);
        Assert.Equal(("https://push.example.com/bia", "Votação aberta: Domingo", $"/jogos/{dayId}"), (sent.Endpoint, sent.Title, sent.Url));
        Assert.Equal("Jogo de domingo, 27/12: 5 x 3. Vote nos craques e perebas.", sent.Body);
    }

    [Fact]
    public async Task Notifications_InvitationGoesToTheGuest_AndJoinRequestToTheBoard()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var clubId = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        await ana.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/ana", keys = new { p256dh = "chave", auth = "segredo" } });
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/bia", keys = new { p256dh = "chave", auth = "segredo" } });
        var caio = await _factory.SignUpAsync("Caio");

        await ana.PostAsync($"/api/clubs/{clubId}/invitations", new { personId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId });
        await caio.PostAsync($"/api/clubs/{clubId}/join-requests");
        await _factory.DeliverAsync();

        Assert.Equal(
            [
                ("https://push.example.com/bia", "Convite do Clube da Ana", "/"),
                ("https://push.example.com/ana", "Pedido para entrar no Clube da Ana", $"/clubes/{clubId}?aba=membros"),
            ],
            _factory.Push.Sent.Select(s => (s.Endpoint, s.Title, s.Url)));
        Assert.Equal("Caio quer entrar no clube.", _factory.Push.Sent[1].Body);
    }

    [Fact]
    public async Task Notifications_DeviceThatNoLongerExists_IsForgotten()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var clubId = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        await ana.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/velho", keys = new { p256dh = "chave", auth = "segredo" } });
        _factory.Push.Gone["https://push.example.com/velho"] = true;

        await (await _factory.SignUpAsync("Bia")).PostAsync($"/api/clubs/{clubId}/join-requests");
        await _factory.DeliverAsync();

        Assert.Single(_factory.Push.Sent);
        Assert.Equal(0, await Db(db => db.PushDevices.CountAsync()));
        Assert.Equal(0, await Db(db => db.QueuedNotifications.CountAsync()));
    }

    [Fact]
    public async Task Notifications_WhenOneDeviceFails_OnlyThatOneIsRetried_UntilItWorks()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var clubId = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        foreach (var device in new[] { "celular", "tablet" })
        {
            await ana.PutAsync("/api/notifications/devices", new { endpoint = $"https://push.example.com/{device}", keys = new { p256dh = "chave", auth = "segredo" } });
        }

        _factory.Push.Failing["https://push.example.com/tablet"] = true;
        await (await _factory.SignUpAsync("Bia")).PostAsync($"/api/clubs/{clubId}/join-requests");
        // Nada sai dentro da requisição: o aviso está no banco, onde sobrevive a uma queda da API.
        Assert.Empty(_factory.Push.Sent);
        Assert.Equal(1, await Db(db => db.QueuedNotifications.CountAsync()));

        await _factory.DeliverAsync();
        Assert.Equal("https://push.example.com/celular", Assert.Single(_factory.Push.Sent).Endpoint);

        _factory.Push.Failing.Clear();
        await _factory.DeliverAsync();
        Assert.Single(_factory.Push.Sent);
        await _factory.DeliverAsync(TimeSpan.FromMinutes(2));
        Assert.Equal(["https://push.example.com/celular", "https://push.example.com/tablet"], _factory.Push.Sent.Select(s => s.Endpoint));
        Assert.Equal(0, await Db(db => db.QueuedNotifications.CountAsync()));
    }

    [Fact]
    public async Task Notifications_InterruptedAreReleased_OldAreDropped_AndNothingIsKeptWithoutTheKeys()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var clubId = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        await ana.PutAsync("/api/notifications/devices", new { endpoint = "https://push.example.com/ana", keys = new { p256dh = "chave", auth = "segredo" } });
        await (await _factory.SignUpAsync("Bia")).PostAsync($"/api/clubs/{clubId}/join-requests");

        // Reservado por outra cópia da API, que caiu antes de mandar.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var now = DateTime.UtcNow;
            Assert.NotNull(await scope.ServiceProvider.GetRequiredService<IQueuedNotificationRepository>().ClaimNextAsync(now, now.AddMinutes(5), CancellationToken.None));
        }

        await _factory.DeliverAsync();
        Assert.Empty(_factory.Push.Sent);
        await _factory.DeliverAsync(TimeSpan.FromMinutes(6));
        Assert.Single(_factory.Push.Sent);

        await (await _factory.SignUpAsync("Caio")).PostAsync($"/api/clubs/{clubId}/join-requests");
        await _factory.DeliverAsync(TimeSpan.FromHours(25));
        Assert.Single(_factory.Push.Sent);
        Assert.Equal(0, await Db(db => db.QueuedNotifications.CountAsync()));

        _factory.Push.PublicKey = null;
        await (await _factory.SignUpAsync("Davi")).PostAsync($"/api/clubs/{clubId}/join-requests");
        Assert.Equal(0, await Db(db => db.QueuedNotifications.CountAsync()));
    }

    /// <summary>Consulta direto no banco de teste.</summary>
    private async Task<T> Db<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Entra no clube por convite, com um aparelho cadastrado.</summary>
    private async Task<(ApiClient Client, Guid PersonId)> JoinWithDeviceAsync(ApiClient president, Guid clubId, string nickname)
    {
        var client = await _factory.SignUpAsync(nickname);
        var personId = (await client.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        await president.PostAsync($"/api/clubs/{clubId}/invitations", new { personId });
        await client.PostAsync($"/api/clubs/{clubId}/invitations/answer", new { accept = true });
        await client.PutAsync("/api/notifications/devices", new { endpoint = $"https://push.example.com/{nickname.ToLowerInvariant()}", keys = new { p256dh = "chave", auth = "segredo" } });
        await _factory.DeliverAsync();
        _factory.Push.Clear();
        return (client, personId);
    }

    [Fact]
    public async Task Me_AccountLinkedToAPlayerWithoutProfile_AsksToCompleteIt()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", NewClub("Clube da Ana"));
        var guest = await ana.CreateAsync($"/api/clubs/{club}/members", new { name = "Zeca" });
        var zeca = new ApiClient(_factory.CreateClient());
        await zeca.PostAsync("/api/auth/register", new { email = "zeca@example.com", password = "senha-de-teste", acceptedPrivacy = true });
        using (var scope = _factory.Services.CreateScope())
        {
            // Conta ligada à mão ao jogador que já existia, antes de ele preencher o cadastro.
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userId = (await db.Users.SingleAsync(u => u.Email == "zeca@example.com")).Id;
            await db.Set<Person>().Where(p => p.Id == guest).ExecuteUpdateAsync(s => s.SetProperty(p => p.UserId, userId));
        }

        var me = await zeca.GetAsync<MeResponse>("/api/me");
        Assert.Equal((guest, (ProfileRequest?)null), (me.PersonId!.Value, me.Profile));
        await zeca.PutAsync("/api/me", new ProfileRequest("José", "Souza", "Zeca", 80, 175, new DateOnly(1995, 1, 1), Laterality.Left, Laterality.Right, [Modality.Futsal], []));
        Assert.Equal((guest, "José"), ((await zeca.GetAsync<MeResponse>("/api/me")).PersonId!.Value, (await zeca.GetAsync<MeResponse>("/api/me")).Profile!.FirstName));
    }

    [Fact]
    public async Task SimultaneousChangesToTheSameList_OnlyTheFirstIsSaved()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (_, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2026-12-20", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();
        var (dbA, dbB) = (first.ServiceProvider.GetRequiredService<AppDbContext>(), second.ServiceProvider.GetRequiredService<AppDbContext>());
        var (dayA, dayB) = (await dbA.GameDays.SingleAsync(d => d.Id == dayId), await dbB.GameDays.SingleAsync(d => d.Id == dayId));

        dayA.Withdraw(dayA.FindByPerson(people[1])!.Id, new DateOnly(2026, 12, 1));
        dayB.Withdraw(dayB.FindByPerson(people[2])!.Id, new DateOnly(2026, 12, 1));
        await dbA.SaveAsync(CancellationToken.None);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => dbB.SaveAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Voting_OnlyPlayers_SecretAndUntilTheNextGame()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = people[0], secondId = people[1] });
        await ana.PostAsync($"/api/championships/{championshipId}/seasons", new { name = "2020", startsOn = "2020-01-01", endsOn = "2020-12-31" });
        var dayId = await ana.CreateAsync(
            $"/api/championships/{championshipId}/game-days", new { date = "2020-01-05", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        var (url, vote) = ($"/api/game-days/{dayId}/voting", $"/api/game-days/{dayId}/ballot");
        await ana.PostAsync($"/api/game-days/{dayId}/close");
        var day = await ana.GetAsync<GameDayDetails>($"/api/game-days/{dayId}");
        var others = day.Playing.Select(e => e.Id).Where(id => id != day.CoachEntryId && id != day.PartnerEntryId).ToList();
        await ana.PutAsync($"/api/game-days/{dayId}/sides", new { sideA = others.Take(2), sideB = others.Skip(2) });
        await ana.PutAsync($"/api/game-days/{dayId}/choice", new { side = "B" });
        Guid EntryOf(Guid personId) => day.Playing.Single(e => e.Person!.Id == personId).Id;
        async Task<HttpStatusCode> VoteAsync(ApiClient client, Guid target, int score) => (await client.Http.PostAsJsonAsync(
            vote, new { scores = new[] { new { entryId = target, score } }, bestEntryId = target, worstEntryId = (Guid?)null })).StatusCode;
        var (mine, target) = (EntryOf(people[0]), EntryOf(people[2]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, target, 5));
        await ana.PutAsync($"/api/game-days/{dayId}/result", new { scoreA = 2, scoreB = 1 });

        // Membro que não jogou vê o resultado, mas não vota.
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        Assert.Equal(HttpStatusCode.Forbidden, await VoteAsync(bia, target, 5));

        // Quem jogou só vê o resultado depois de votar, e não vota em si.
        var before = await ana.GetAsync<GameVoting>(url);
        Assert.True(before.CanVote);
        Assert.All(before.Entries, e => Assert.Null(e.Result));
        var profilesUrl = $"/api/championships/{championshipId}/profiles?seasonId={(await ana.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).Seasons.Single(s => s.Name == "2020").Id}";
        var unseen = await ana.GetAsync<SeasonProfiles>(profilesUrl);
        Assert.Equal((1, null), (unseen.HiddenGames, unseen.Players.Single(p => p.Person.Id == people[2]).SeasonAverage));
        var awardsUrl = $"/api/championships/{championshipId}/awards";
        var hidden = await ana.GetAsync<ChampionshipAwards>(awardsUrl);
        Assert.Equal((1, 0), (hidden.HiddenGames, hidden.Games.Count));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, mine, 5));
        Assert.Equal(HttpStatusCode.OK, await VoteAsync(ana, target, 5));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, target, 4));
        var after = await ana.GetAsync<GameVoting>(url);
        Assert.Equal((true, 1, target), (after.HasVoted, after.Ballots, after.MyBestEntryId!.Value));
        Assert.Equal(new VotingResult(5m, 1, 1, 0, true, false), after.Entries.Single(e => e.Id == target).Result);
        var profiles = await ana.GetAsync<SeasonProfiles>(profilesUrl);
        var (rated, self) = (profiles.Players.Single(p => p.Person.Id == people[2]), profiles.Players.Single(p => p.Person.Id == people[0]));
        Assert.Equal((0, "2020", 5m, 1), (profiles.HiddenGames, profiles.SeasonName, rated.SeasonAverage!.Value, rated.RatedGames));
        // A ficha do clube tem todos os membros e usa a temporada atual, que não tem o jogo de 2020.
        var ofTheClub = await ana.GetAsync<SeasonProfiles>($"/api/clubs/{clubId}/profiles");
        Assert.Equal(178, ofTheClub.Players.Single(p => p.Person.Id == people[0]).HeightCm);
        Assert.All(people, id => Assert.Null(ofTheClub.Players.Single(p => p.Person.Id == id).SeasonAverage));
        Assert.Equal((178, Laterality.Right, Laterality.Both), (self.HeightCm!.Value, self.PreferredFoot!.Value, self.PreferredHand!.Value));
        Assert.Null(rated.HeightCm);
        var seenByBia = (await bia.GetAsync<GameVoting>(url)).Entries.Single(e => e.Id == target);
        Assert.Null(seenByBia.MyScore);
        Assert.Equal(5m, seenByBia.Result!.Average);

        var awards = Assert.Single((await ana.GetAsync<ChampionshipAwards>(awardsUrl)).Games);
        Assert.Equal((true, 1, people[2]), (awards.IsOpen, awards.Best.Votes, Assert.Single(awards.Best.People)!.Id));
        Assert.Empty(awards.Worst.People);
        // Por temporada, não por ano: a de 2026 não tem o jogo de 2020.
        var seasons = (await ana.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).Seasons;
        Assert.Single((await ana.GetAsync<ChampionshipAwards>($"{awardsUrl}?seasonId={seasons.Single(s => s.Name == "2020").Id}")).Games);
        Assert.Empty((await ana.GetAsync<ChampionshipAwards>($"{awardsUrl}?seasonId={seasons.Single(s => s.Name != "2020").Id}")).Games);
        Assert.Equal(HttpStatusCode.NotFound, (await ana.Http.GetAsync($"{awardsUrl}?seasonId={Guid.NewGuid()}")).StatusCode);

        // O jogo seguinte, já passado, fecha a votação.
        await ana.CreateAsync($"/api/championships/{championshipId}/game-days", new { date = "2020-01-12", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, target, 1));
        var closed = await ana.GetAsync<GameVoting>(url);
        Assert.False(closed.IsOpen);
        Assert.Equal(new DateOnly(2020, 1, 12), closed.ClosesOn);
    }


    /// <summary>Clube com campeonato 3 x 3. O índice 0 é a presidente; os outros não têm conta.</summary>
    private static async Task<(Guid ClubId, Guid ChampionshipId, List<Guid> People)> CreateChampionshipAsync(ApiClient president, int regulars)
    {
        var clubId = await president.CreateAsync("/api/clubs", NewClub("Clube de teste"));
        var championshipId = await president.CreateAsync($"/api/clubs/{clubId}/championships", NewChampionship);
        List<Guid> people = [(await president.GetAsync<MeResponse>("/api/me")).PersonId!.Value];
        for (var i = 1; i < regulars; i++)
        {
            people.Add(await president.CreateAsync($"/api/clubs/{clubId}/members", new { name = $"Jogador {i}" }));
        }

        await president.PutAsync($"/api/clubs/{clubId}/regulars", new { personIds = people });

        return (clubId, championshipId, people);
    }

    private static Task SetKindAsync(ApiClient board, Guid clubId, Guid personId, string kind) => board.PutAsync(
        $"/api/clubs/{clubId}/members/{personId}", new { kind, positions = (object?)null, rating = (int?)null });
}
