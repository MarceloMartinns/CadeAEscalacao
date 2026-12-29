using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Bets;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Forum;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Application.Records;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Api.Tests;

/// <summary>Resenha, apostas e recordes, de ponta a ponta.</summary>
public sealed class ClubLifeTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Forum_MembersPostVoteCommentAndLike_AndOnlyAuthorOrBoardDelete()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var outsider = await _factory.SignUpAsync("Caio");
        var url = $"/api/clubs/{clubId}/topics";
        Assert.Equal(HttpStatusCode.Forbidden, (await outsider.Http.GetAsync(url)).StatusCode);

        var poll = await ana.CreateAsync(url, new { title = "Camisa de 2027", body = "Escolham", options = new[] { "Verde", "Branca" } });
        var chat = await bia.CreateAsync(url, new { title = "Churrasco", body = (string?)null });
        var details = await bia.GetAsync<TopicDetails>($"/api/topics/{poll}");
        await bia.PutAsync($"/api/topics/{poll}/vote", new { optionId = details.Options[1].Id });
        await ana.PutAsync($"/api/topics/{poll}/vote", new { optionId = details.Options[1].Id });
        await bia.PutAsync($"/api/topics/{poll}/like", new { liked = true });
        var comment = await bia.CreateAsync($"/api/topics/{poll}/comments", new { text = "Branca, claro" });
        await ana.PutAsync($"/api/topics/{poll}/comments/{comment}/like", new { liked = true });

        details = await bia.GetAsync<TopicDetails>($"/api/topics/{poll}");
        Assert.Equal([0, 2], details.Options.Select(o => o.Votes));
        Assert.Equal((details.Options[1].Id, 1, true, false), (details.MyOptionId, details.Likes, details.LikedByMe, details.CanDelete));
        Assert.True(Assert.Single(details.Comments) is { Text: "Branca, claro", Likes: 1, LikedByMe: false, CanDelete: true });

        // O comentário deixa a enquete no topo da lista.
        var list = await ana.GetAsync<List<TopicSummary>>(url);
        Assert.Equal([poll, chat], list.Select(t => t.Id));
        Assert.True(list[0] is { IsPoll: true, Comments: 1, Likes: 1, LikedByMe: false });
        Assert.Equal("Bia", list[1].Author.Name);

        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.DeleteAsync($"/api/topics/{poll}")).StatusCode);
        await ana.DeleteAsync($"/api/topics/{poll}/comments/{comment}");
        await ana.DeleteAsync($"/api/topics/{chat}");
        Assert.Equal([poll], (await bia.GetAsync<List<TopicSummary>>(url)).Select(t => t.Id));
        Assert.Empty((await bia.GetAsync<TopicDetails>($"/api/topics/{poll}")).Comments);
    }

    [Fact]
    public async Task Sections_TheBoardTurnsThemOff_AndTheContentComesBack()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var url = $"/api/clubs/{clubId}";
        var topic = await ana.CreateAsync($"{url}/topics", new { title = "Churrasco", body = (string?)null });
        var record = await ana.CreateAsync($"{url}/records", new { title = "Mais gols" });
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"{url}/sections/Forum", new { enabled = false })).StatusCode);

        string[] sections = ["Forum", "Bets", "Records"];
        foreach (var section in sections)
        {
            await ana.PutAsync($"{url}/sections/{section}", new { enabled = false });
        }

        Assert.Equal([ClubSection.Forum, ClubSection.Bets, ClubSection.Records], (await bia.GetAsync<ClubDetails>(url)).HiddenSections);
        foreach (var path in new[] { $"{url}/topics", $"/api/topics/{topic}", $"{url}/bets", $"{url}/records" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await ana.Http.GetAsync(path)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await ana.Http.DeleteAsync($"/api/records/{record}")).StatusCode);

        foreach (var section in sections)
        {
            await ana.PutAsync($"{url}/sections/{section}", new { enabled = true });
        }

        Assert.Equal(topic, Assert.Single(await bia.GetAsync<List<TopicSummary>>($"{url}/topics")).Id);
        Assert.Single((await bia.GetAsync<ClubRecords>($"{url}/records")).Records);
        await bia.GetAsync<ClubBets>($"{url}/bets");
    }

    [Fact]
    public async Task Bets_FriendlyPoolIsSplitAmongWhoGotItRight()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var friendly = await ana.CreateAsync($"/api/clubs/{clubId}/friendlies",
            new FriendlyRequest(null, "Bairro", Modality.Futsal, DateTimeOffset.UtcNow.AddDays(7), null, null));
        var url = $"/api/clubs/{clubId}/bets/friendlies/{friendly}";

        await ana.PutAsync(url, new { pick = "Win", amount = 100 });
        await bia.PutAsync(url, new { pick = "Draw", amount = 50 });
        // Trocar a aposta devolve os pontos da anterior antes de conferir o saldo.
        await bia.PutAsync(url, new { pick = "Loss", amount = 1000 });
        await bia.PutAsync(url, new { pick = "Loss", amount = 300 });
        var tooMuch = await ana.Http.PutAsJsonAsync(url, new { pick = "Win", amount = 1001 }, ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMuch.StatusCode);

        var bets = await bia.GetAsync<ClubBets>($"/api/clubs/{clubId}/bets");
        Assert.Equal(700, bets.Available);
        var market = Assert.Single(bets.Markets);
        Assert.True(market is { Kind: BetMarketKind.Friendly, Status: BetMarketStatus.Open, Pool: 400, Title: "Amistoso contra Bairro", Mine: { Pick: "Loss", Amount: 300, Payout: null } });
        Assert.Equal(["Vitória do Clube de teste", "Empate", "Vitória do Bairro"], market.Options.Select(o => o.Label));
        Assert.Equal([100, 0, 300], market.Options.Select(o => o.Stake));

        await ana.PutAsync($"/api/friendlies/{friendly}/result", new { score = 3, opponentScore = 1 });
        var closed = await bia.Http.PutAsJsonAsync(url, new { pick = "Win", amount = 10 }, ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, closed.StatusCode);

        bets = await bia.GetAsync<ClubBets>($"/api/clubs/{clubId}/bets");
        Assert.True(Assert.Single(bets.Markets) is { Status: BetMarketStatus.Settled, Mine.Payout: 0, WinningKeys: ["Win"] });
        Assert.Equal([("Ana", 1300, 1), ("Bia", 700, 0)], bets.Bettors.Select(b => (b.Person.Name, b.Balance, b.Hits)));
    }

    [Fact]
    public async Task Bets_SeasonWinnerIsAMember_AndCanBeWithdrawnWhileOpen()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var championshipId = await ana.CreateAsync($"/api/clubs/{clubId}/championships", new CreateChampionshipRequest(
            new ChampionshipRequest("Domingo", Modality.Futsal, 3, DayOfWeek.Sunday, new TimeOnly(9, 0), null, ScoringRule.Default, new(SubstituteOrder.SignUp)),
            new SeasonRequest("Temporada 2090", new DateOnly(2090, 1, 1), new DateOnly(2090, 12, 31))));
        var anaId = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var seasonId = (await ana.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}")).Seasons.Single().Id;
        var url = $"/api/clubs/{clubId}/bets/seasons/{seasonId}";

        var outsider = await bia.Http.PutAsJsonAsync(url, new { pick = Guid.NewGuid().ToString(), amount = 10 }, ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, outsider.StatusCode);
        await bia.PutAsync(url, new { pick = anaId.ToString(), amount = 250 });

        var market = Assert.Single((await bia.GetAsync<ClubBets>($"/api/clubs/{clubId}/bets")).Markets);
        Assert.True(market is { Kind: BetMarketKind.Season, Title: "Quem termina em 1º: Domingo", Status: BetMarketStatus.Open, Pool: 250 });
        Assert.Equal(["Ana", "Bia"], market.Options.Select(o => o.Label).Order());
        Assert.Contains(market.Options, o => o is { Label: "Ana", Stake: 250, Bettors: 1 });

        await bia.DeleteAsync(url);
        var bets = await bia.GetAsync<ClubBets>($"/api/clubs/{clubId}/bets");
        Assert.Equal(1000, bets.Available);
        Assert.Null(Assert.Single(bets.Markets).Mine);
    }

    [Fact]
    public async Task Records_BoardKeepsThem_WithSeasonsToFilter()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var championshipId = await ana.CreateAsync($"/api/clubs/{clubId}/championships", new CreateChampionshipRequest(
            new ChampionshipRequest("Domingo", Modality.Futsal, 3, DayOfWeek.Sunday, new TimeOnly(9, 0), null, ScoringRule.Default, new(SubstituteOrder.SignUp)),
            new SeasonRequest("Temporada 2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))));
        var url = $"/api/clubs/{clubId}/records";
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync(url, new { title = "Gols" }, ApiFactory.JsonOptions)).StatusCode);

        var goals = await ana.CreateAsync(url, new { title = "Gols em 1 jogo" });
        var seasons = (await bia.GetAsync<ClubRecords>(url)).Seasons;
        var season = Assert.Single(seasons);
        Assert.Equal((championshipId, "Domingo", "Temporada 2026"), (season.ChampionshipId, season.ChampionshipName, season.SeasonName));

        await ana.CreateAsync($"/api/records/{goals}/marks", new { personId = biaId, value = 5, seasonId = season.SeasonId, date = "2026-03-01" });
        var old = await ana.CreateAsync($"/api/records/{goals}/marks", new { personId = biaId, value = 4, seasonId = (Guid?)null, date = (DateOnly?)null });
        var unknownSeason = await ana.Http.PostAsJsonAsync($"/api/records/{goals}/marks", new { personId = biaId, value = 1, seasonId = Guid.NewGuid() }, ApiFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknownSeason.StatusCode);
        await ana.PutAsync($"/api/records/{goals}/marks/{old}", new { personId = biaId, value = 8, seasonId = (Guid?)null, date = (DateOnly?)null });
        await ana.PutAsync($"/api/records/{goals}", new { title = "Gols num jogo" });

        var records = await bia.GetAsync<ClubRecords>(url);
        Assert.False(records.CanManage);
        var record = Assert.Single(records.Records);
        Assert.Equal("Gols num jogo", record.Title);
        Assert.Equal([(8, null, null), (5, season.SeasonId, new DateOnly(2026, 3, 1))], record.Marks.Select(m => (m.Value, m.SeasonId, m.Date)));
        Assert.Equal("Bia", record.Marks[0].Person.Name);

        await ana.DeleteAsync($"/api/records/{goals}/marks/{old}");
        Assert.Single((await ana.GetAsync<ClubRecords>(url)).Records[0].Marks);
        await ana.DeleteAsync($"/api/records/{goals}");
        Assert.True(await ana.GetAsync<ClubRecords>(url) is { CanManage: true, Records: [] });
    }

    [Fact]
    public async Task ClubContact_MembersSeeThePix_AndTheHiddenContactStaysWithTheBoard()
    {
        var (ana, bia, clubId) = await ClubWithTwoAsync();
        var url = $"/api/clubs/{clubId}";
        Assert.Equal(new ClubContact(null, null, false), (await ana.GetAsync<ClubDetails>(url)).Contact);

        await ana.PutAsync($"{url}/contact", new { pixKey = " pix@example.com ", contact = "(51) 90000-0000", isContactHidden = false });
        Assert.Equal(new ClubContact("pix@example.com", "(51) 90000-0000", false), (await bia.GetAsync<ClubDetails>(url)).Contact);

        await ana.PutAsync($"{url}/contact", new { pixKey = "pix@example.com", contact = "(51) 90000-0000", isContactHidden = true });
        // Para o membro, nem o contato nem o aviso de que ele está escondido.
        Assert.Equal(new ClubContact("pix@example.com", null, false), (await bia.GetAsync<ClubDetails>(url)).Contact);
        Assert.Equal(new ClubContact("pix@example.com", "(51) 90000-0000", true), (await ana.GetAsync<ClubDetails>(url)).Contact);

        // A busca, aberta a quem não é do clube, não leva estes dados.
        var search = await (await _factory.SignUpAsync("Caio")).Http.GetStringAsync("/api/clubs/search?text=Clube");
        Assert.Contains("Clube de teste", search);
        Assert.DoesNotContain("pix@example.com", search);

        var body = new { pixKey = "outro@example.com", contact = (string?)null, isContactHidden = false };
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PutAsJsonAsync($"{url}/contact", body, ApiFactory.JsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await ana.Http.PutAsJsonAsync($"{url}/contact", body with { pixKey = new string('x', 141) }, ApiFactory.JsonOptions)).StatusCode);
    }

    /// <summary>Clube da Ana, presidente, com a Bia como membro.</summary>
    private async Task<(ApiClient Ana, ApiClient Bia, Guid ClubId)> ClubWithTwoAsync()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var clubId = await ana.CreateAsync("/api/clubs", new ClubRequest("Clube de teste", "Clube de teste", ["#166534"], "BR", null, Enum.GetValues<Modality>(), IsPublic: true));
        var bia = await _factory.SignUpAsync("Bia");
        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        var request = (await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests.Single(r => r.Person.Id == biaId);
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        return (ana, bia, clubId);
    }
}
