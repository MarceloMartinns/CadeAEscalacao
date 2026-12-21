using System.Net;
using System.Net.Http.Json;
using CadeAEscalacao.Application.Championships;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.GameDays;
using CadeAEscalacao.Application.Home;
using CadeAEscalacao.Application.People;
using CadeAEscalacao.Application.Tournaments;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Tournaments;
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

    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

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
        var club = await ana.CreateAsync("/api/clubs", new { name = "Clube" });
        Assert.Equal("Ana Teste", Assert.Single((await ana.GetAsync<ClubDetails>($"/api/clubs/{club}")).Members).Person.Name);
    }

    [Fact]
    public async Task Championship_StartsWithADatedSeason_ThatCanBeEdited()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", new { name = "Clube" });
        var url = $"/api/championships/{await ana.CreateAsync($"/api/clubs/{club}/championships", NewChampionship)}";
        var season = Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Seasons);
        Assert.Equal((new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)), (season.StartsOn, season.EndsOn));

        await ana.PutAsync($"{url}/seasons/{season.Id}", new SeasonRequest("1º semestre", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30)));

        Assert.Equal(
            new SeasonDto(season.Id, "1º semestre", new DateOnly(2026, 2, 1), new DateOnly(2026, 6, 30)),
            Assert.Single((await ana.GetAsync<ChampionshipDetails>(url)).Seasons));
    }

    [Fact]
    public async Task GameDay_FromTheListToTheRanking()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var (clubId, championshipId, people) = await CreateChampionshipAsync(ana, regulars: 6);
        var me = (await ana.GetAsync<MeResponse>("/api/me")).PersonId!.Value;
        await ana.PostAsync($"/api/championships/{championshipId}/pairs", new { firstId = me, secondId = people[1] });
        var substitute = await ana.CreateAsync($"/api/clubs/{clubId}/members", new { name = "Suplente" });
        await ana.PostAsync($"/api/championships/{championshipId}/players", new { personId = substitute, kind = "FixedSubstitute" });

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
        await ana.PutAsync($"/api/game-days/{dayId}/result", new { scoreA = 5, scoreB = 3 });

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
        Assert.Equal(people[0], championship.Roster.Single(p => p.Person.Id == biaId).PartnerId);
        Assert.DoesNotContain(championship.Roster, p => p.Person.Id == people[1]);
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
            $"/api/championships/{championshipId}/players/{people[1]}", new { kind = "Regular", positions = new[] { "Goalkeeper" }, rating = 4 });
        var bia = await _factory.SignUpAsync("Bia");

        // De fora do clube não vê nada.
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.GetAsync($"/api/championships/{championshipId}")).StatusCode);

        await bia.PostAsync($"/api/clubs/{clubId}/join-requests");
        var request = (await ana.GetAsync<ClubDetails>($"/api/clubs/{clubId}")).JoinRequests[0];
        await ana.PostAsync($"/api/clubs/{clubId}/join-requests/{request.Id}/approve");
        var biaId = (await bia.GetAsync<MeResponse>("/api/me")).PersonId!.Value;

        // Membro vê, mas não administra nem vê a nota da diretoria.
        var seen = await bia.GetAsync<ChampionshipDetails>($"/api/championships/{championshipId}");
        Assert.All(seen.Roster, p => Assert.Null(p.Rating));
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync($"/api/clubs/{clubId}/members", new { name = "X" })).StatusCode);

        // Vice administra, mas não mexe no poder.
        await ana.PutAsync($"/api/clubs/{clubId}/members/{biaId}/vice-president", new { isVicePresident = true });
        await bia.CreateAsync($"/api/clubs/{clubId}/members", new { name = "Novo" });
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

    [Fact]
    public async Task Tournament_TwoClubsAndTwoTeamsOfTheSameClub()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var bia = await _factory.SignUpAsync("Bia");
        var home = await ana.CreateAsync("/api/clubs", new { name = "Clube da Ana" });
        var away = await bia.CreateAsync("/api/clubs", new { name = "Clube da Bia" });
        var purple = await CreateTeamAsync(ana, home, "Roxo");
        var green = await CreateTeamAsync(ana, home, "Verde");
        var guests = await CreateTeamAsync(bia, away, "Visitantes");
        var id = await ana.CreateAsync($"/api/clubs/{home}/tournaments", new
        {
            name = "Copa", modality = "Futsal", format = "Knockout", scoring = (object?)null, startsOn = "2026-08-01", endsOn = "2026-11-30", doubleRound = false, groupCount = 2, qualifiersPerGroup = 2,
        });

        await ana.PostAsync($"/api/tournaments/{id}/clubs", new { clubId = away });
        Assert.Equal("Invitation", Assert.Single((await bia.GetAsync<HomeResponse>("/api/home")).Alerts).Kind);
        await bia.PostAsync($"/api/tournaments/{id}/clubs/{away}/answer", new { accept = true });
        await ana.PostAsync($"/api/tournaments/{id}/teams", new { teamId = purple });
        await ana.PostAsync($"/api/tournaments/{id}/teams", new { teamId = green });
        await bia.PostAsync($"/api/tournaments/{id}/teams", new { teamId = guests });
        Assert.Equal(HttpStatusCode.Forbidden, (await bia.Http.PostAsJsonAsync($"/api/tournaments/{id}/start", new { })).StatusCode);
        await ana.PostAsync($"/api/tournaments/{id}/start");

        while ((await ana.GetAsync<TournamentDetails>($"/api/tournaments/{id}")).Fixtures
               .FirstOrDefault(f => f is { HomeScore: null, HomeTeamId: not null, AwayTeamId: not null }) is { } next)
        {
            await ana.PutAsync($"/api/tournaments/{id}/fixtures/{next.Id}/result", new { homeScore = 1, awayScore = 1, penalties = new { home = 5, away = 4 } });
        }

        var final = await bia.GetAsync<TournamentDetails>($"/api/tournaments/{id}");
        Assert.Equal(TournamentStatus.Finished, final.Status);
        Assert.Contains(final.Teams, t => t.Id == final.ChampionTeamId);
        Assert.False(final.IsOrganizer);
    }

    [Fact]
    public async Task Friendly_AgainstAnUnregisteredClub()
    {
        var ana = await _factory.SignUpAsync("Ana");
        var club = await ana.CreateAsync("/api/clubs", new { name = "Clube da Ana" });
        var team = await CreateTeamAsync(ana, club, "Roxo");

        var id = await ana.CreateAsync("/api/friendlies", new
        {
            teamId = team, opponentTeamId = (Guid?)null, opponentName = "Time do Bairro", playsAt = "2026-12-20T09:00:00-03:00", location = "Quadra 2",
        });
        await ana.PutAsync($"/api/friendlies/{id}/result", new { score = 4, opponentScore = 4 });

        var friendly = Assert.Single(await ana.GetAsync<List<FriendlyDto>>($"/api/clubs/{club}/friendlies"));
        Assert.Equal(("Time do Bairro", FriendlyStatus.Finished), (friendly.OpponentName, friendly.Status));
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

        dayA.Withdraw(dayA.FindByPerson(people[1])!.Id);
        dayB.Withdraw(dayB.FindByPerson(people[2])!.Id);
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
        Assert.Equal((2020, 1, 0), (hidden.Year, hidden.HiddenGames, hidden.Games.Count));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, mine, 5));
        Assert.Equal(HttpStatusCode.OK, await VoteAsync(ana, target, 5));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, target, 4));
        var after = await ana.GetAsync<GameVoting>(url);
        Assert.Equal((true, 1, target), (after.HasVoted, after.Ballots, after.MyBestEntryId!.Value));
        Assert.Equal(new VotingResult(5m, 1, 1, 0, true, false), after.Entries.Single(e => e.Id == target).Result);
        var profiles = await ana.GetAsync<SeasonProfiles>(profilesUrl);
        var (rated, self) = (profiles.Players.Single(p => p.Person.Id == people[2]), profiles.Players.Single(p => p.Person.Id == people[0]));
        Assert.Equal((0, "2020", 5m, 1), (profiles.HiddenGames, profiles.SeasonName, rated.SeasonAverage!.Value, rated.RatedGames));
        Assert.Equal((178, Laterality.Right, Laterality.Both), (self.HeightCm!.Value, self.PreferredFoot!.Value, self.PreferredHand!.Value));
        Assert.Null(rated.HeightCm);
        var seenByBia = (await bia.GetAsync<GameVoting>(url)).Entries.Single(e => e.Id == target);
        Assert.Null(seenByBia.MyScore);
        Assert.Equal(5m, seenByBia.Result!.Average);

        var awards = Assert.Single((await ana.GetAsync<ChampionshipAwards>(awardsUrl)).Games);
        Assert.Equal((true, 1, people[2]), (awards.IsOpen, awards.Best.Votes, Assert.Single(awards.Best.People)!.Id));
        Assert.Empty(awards.Worst.People);
        Assert.Empty((await ana.GetAsync<ChampionshipAwards>($"{awardsUrl}?year=2021")).Games);

        // O jogo seguinte, já passado, fecha a votação.
        await ana.CreateAsync($"/api/championships/{championshipId}/game-days", new { date = "2020-01-12", coachPersonId = people[0], absentPersonIds = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await VoteAsync(ana, target, 1));
        var closed = await ana.GetAsync<GameVoting>(url);
        Assert.False(closed.IsOpen);
        Assert.Equal(new DateOnly(2020, 1, 12), closed.ClosesOn);
    }

    private static Task<Guid> CreateTeamAsync(ApiClient client, Guid clubId, string name) => client.CreateAsync(
        $"/api/clubs/{clubId}/teams", new { name, modality = "Futsal", color = "#6D28D9", playerIds = Array.Empty<Guid>() });

    /// <summary>Clube com campeonato 3 x 3. O índice 0 é a presidente; os outros não têm conta.</summary>
    private static async Task<(Guid ClubId, Guid ChampionshipId, List<Guid> People)> CreateChampionshipAsync(ApiClient president, int regulars)
    {
        var clubId = await president.CreateAsync("/api/clubs", new { name = "Clube de teste" });
        var championshipId = await president.CreateAsync($"/api/clubs/{clubId}/championships", NewChampionship);
        List<Guid> people = [(await president.GetAsync<MeResponse>("/api/me")).PersonId!.Value];
        for (var i = 1; i < regulars; i++)
        {
            people.Add(await president.CreateAsync($"/api/clubs/{clubId}/members", new { name = $"Jogador {i}" }));
        }

        foreach (var personId in people)
        {
            await president.PostAsync($"/api/championships/{championshipId}/players", new { personId, kind = "Regular" });
        }

        return (clubId, championshipId, people);
    }
}
