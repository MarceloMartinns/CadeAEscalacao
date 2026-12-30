using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Domain.Tests;

public sealed class TournamentTests
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bia = Guid.NewGuid();
    private static readonly Guid Caio = Guid.NewGuid();

    private static TournamentSettings Settings(
        TournamentFormat format = TournamentFormat.League, ScoringRule? scoring = null, bool doubleRound = false, int groups = 2, int qualifiers = 2, bool isPublic = true, bool allowsDraw = true) =>
        new("Copa de teste", format, scoring ?? ScoringRule.Default, new DateOnly(2026, 8, 1), new DateOnly(2026, 11, 30), doubleRound, groups, qualifiers, null, isPublic, allowsDraw);

    private static TeamSheet Sheet(string name, params Guid[] people) => new(name, "#6D28D9", people, []);

    private static Tournament Open(TournamentKind kind, bool isPublic = true) => Tournament.CreateOpen(Ana, kind, Modality.Futsal, null, Settings(isPublic: isPublic));

    private static (Tournament Tournament, Guid[] Entrants) Started(
        TournamentFormat format, int teams, Modality modality = Modality.Futsal, bool doubleRound = false, int groups = 2, int qualifiers = 2)
    {
        var tournament = Tournament.CreateOpen(
            Ana, TournamentKind.Teams, modality, null, Settings(format, ModalityRules.For(modality).TeamScoring, doubleRound, groups, qualifiers));
        Guid[] ids = [.. Enumerable.Range(1, teams).Select(i => tournament.AddTeam(Sheet($"Equipe {i}")).Id)];
        tournament.Start(ids);
        return (tournament, ids);
    }

    [Fact]
    public void Reschedule_AfterTheDraw_ChangesTheDatesButNeverEndsBeforeItStarts()
    {
        var (tournament, _) = Started(TournamentFormat.League, 4);

        tournament.Reschedule(new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 20));

        Assert.Equal((new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 20)), (tournament.StartsOn, tournament.EndsOn));
        Assert.Throws<DomainException>(() => tournament.Reschedule(new DateOnly(2026, 9, 2), new DateOnly(2026, 9, 1)));
    }

    /// <summary>Registra todos os resultados possíveis com vitória do mandante.</summary>
    private static void PlayAll(Tournament tournament)
    {
        while (tournament.Fixtures.FirstOrDefault(f => f is { HasResult: false, HomeId: not null, AwayId: not null }) is { } next)
        {
            tournament.RegisterResult(next.Id, 2, 0);
        }
    }

    [Fact]
    public void RegisterResult_WithStats_OnlyFromTheTwoTeamsAndWithinTheScore()
    {
        var tournament = Open(TournamentKind.Teams);
        var home = tournament.AddTeam(Sheet("Raios", Bia) with { GuestNames = ["Zeca"] });
        var away = tournament.AddTeam(Sheet("Trovões", Caio));
        var other = tournament.AddTeam(Sheet("Ventos", Ana));
        tournament.Start([home.Id, away.Id, other.Id]);
        var game = tournament.Fixtures.Single(f => new[] { f.HomeId, f.AwayId }.ToHashSet().SetEquals([home.Id, away.Id]));
        Guid Player(Entrant team, Guid? person) => tournament.PlayersOf(team.Id).Single(p => p.PersonId == person).Id;
        var (bia, zeca, caio) = (Player(home, Bia), Player(home, null), Player(away, Caio));
        void Score(params PlayerStats[] stats) => tournament.RegisterResult(game.Id, 2, 2, null, stats);

        Assert.Throws<DomainException>(() => Score(new PlayerStats(Player(other, Ana), 1)));
        Assert.Throws<DomainException>(() => Score(new PlayerStats(bia, 2), new PlayerStats(zeca, 1)));
        Assert.False(game.HasResult);

        Score(new PlayerStats(bia, 1), new PlayerStats(zeca, 1), new PlayerStats(caio, 1));
        Score(new PlayerStats(bia, 2), new PlayerStats(caio, 1));
        Assert.Equal([(bia, 2), (caio, 1)], tournament.Stats.OrderByDescending(s => s.Goals).Select(s => (s.PlayerId, s.Goals)));

        // Só um cartão também conta.
        Score(new PlayerStats(bia, 2), new PlayerStats(caio, YellowCards: 1));
        Assert.Equal((0, 1), tournament.Stats.Where(s => s.PlayerId == caio).Select(s => (s.Goals, s.YellowCards)).Single());
        Score(new PlayerStats(bia, 2), new PlayerStats(caio, 1));

        // Quem tem gols não some da equipe por uma edição; quem não tem, sai.
        Assert.Throws<DomainException>(() => tournament.UpdateTeam(home.Id, Sheet("Raios") with { GuestNames = ["Zeca"] }));
        tournament.UpdateTeam(home.Id, Sheet("Raios", Bia));

        // Quem sai do clube leva os gols; o placar fica.
        tournament.RemovePlayer(Bia);
        Assert.Equal(caio, Assert.Single(tournament.Stats).PlayerId);
        Assert.Equal((2, 2), (game.HomeScore, game.AwayScore));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(8)]
    public void RoundRobin_EveryPairMeetsOnceAndNobodyPlaysTwiceInARound(int count)
    {
        var teams = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

        var rounds = FixtureGenerator.RoundRobin(teams);

        var games = rounds.SelectMany(r => r).ToList();
        Assert.Equal(count * (count - 1) / 2, games.Count);
        Assert.Equal(games.Count, games.Select(g => g.Home.CompareTo(g.Away) < 0 ? g : (g.Away, g.Home)).Distinct().Count());
        Assert.All(rounds, r => Assert.Equal(r.Count * 2, r.SelectMany(g => new[] { g.Home, g.Away }).Distinct().Count()));
    }

    [Fact]
    public void League_DoubleRound_SwapsHomeAndFinishesWithAChampion()
    {
        var (tournament, _) = Started(TournamentFormat.League, 4, doubleRound: true);
        Assert.Equal(12, tournament.Fixtures.Count);
        Assert.Equal(12, tournament.Fixtures.Select(f => (f.HomeId, f.AwayId)).Distinct().Count());

        PlayAll(tournament);

        Assert.Equal(TournamentStatus.Finished, tournament.Status);
        Assert.Equal(tournament.StandingsOf(null)[0].EntrantId, tournament.ChampionId);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(13)]
    public void Knockout_WithAnyNumberOfTeams_HasOneGameLessThanTeamsAndAChampion(int teams)
    {
        var (tournament, _) = Started(TournamentFormat.Knockout, teams);

        PlayAll(tournament);

        Assert.Equal(teams - 1, tournament.Fixtures.Count);
        Assert.All(tournament.Fixtures, f => Assert.True(f.HasResult));
        Assert.Equal(TournamentStatus.Finished, tournament.Status);
        Assert.NotNull(tournament.ChampionId);
    }

    [Fact]
    public void Knockout_DrawNeedsPenaltiesAndTheirWinnerAdvances()
    {
        var (tournament, _) = Started(TournamentFormat.Knockout, 4);
        var semifinal = tournament.Fixtures.First(f => f is { Round: 1, Slot: 0 });
        Assert.Throws<DomainException>(() => tournament.RegisterResult(semifinal.Id, 1, 1));

        tournament.RegisterResult(semifinal.Id, 1, 1, new PenaltyScore(3, 4));

        Assert.Equal(semifinal.AwayId, tournament.Fixtures.Single(f => f.Round == 2).HomeId);
    }

    [Fact]
    public void Knockout_CorrectingAResultChangesWhoAdvancesUntilTheNextGameIsPlayed()
    {
        var (tournament, _) = Started(TournamentFormat.Knockout, 4);
        var (first, second) = (tournament.Fixtures.First(f => f.Slot == 0), tournament.Fixtures.First(f => f.Slot == 1));
        tournament.RegisterResult(first.Id, 1, 0);
        tournament.RegisterResult(second.Id, 1, 0);
        var final = tournament.Fixtures.Single(f => f.Round == 2);

        tournament.RegisterResult(first.Id, 0, 1);
        Assert.Equal(first.AwayId, final.HomeId);

        tournament.RegisterResult(final.Id, 1, 0);
        Assert.Throws<DomainException>(() => tournament.RegisterResult(first.Id, 1, 0));
    }

    [Theory]
    [InlineData(6, 2, 2)]
    [InlineData(9, 3, 2)]
    [InlineData(12, 4, 2)]
    public void GroupsAndKnockout_FirstKnockoutRoundAvoidsTeamsFromTheSameGroup(int teams, int groups, int qualifiers)
    {
        var (tournament, _) = Started(TournamentFormat.GroupsAndKnockout, teams, groups: groups, qualifiers: qualifiers);
        Assert.Throws<DomainException>(tournament.StartKnockout);
        PlayAll(tournament);

        tournament.StartKnockout();

        var groupOf = tournament.Entrants.ToDictionary(e => e.Id, e => e.Group);
        Assert.All(
            tournament.Fixtures.Where(f => f is { IsKnockout: true, Round: 1 }),
            f => Assert.NotEqual(groupOf[f.HomeId!.Value], groupOf[f.AwayId!.Value]));
        PlayAll(tournament);
        Assert.Equal(TournamentStatus.Finished, tournament.Status);
    }

    [Theory]
    [InlineData(3, 0, 3, 0)]
    [InlineData(3, 1, 3, 0)]
    [InlineData(3, 2, 2, 1)]
    public void Volleyball_TieBreakSharesThePoints(int home, int away, int homePoints, int awayPoints)
    {
        var (tournament, _) = Started(TournamentFormat.League, 2, Modality.Volleyball);
        var game = tournament.Fixtures[0];

        tournament.RegisterResult(game.Id, home, away);

        var standings = tournament.StandingsOf(null).ToDictionary(l => l.EntrantId, l => l.Points);
        Assert.Equal(homePoints, standings[game.HomeId!.Value]);
        Assert.Equal(awayPoints, standings[game.AwayId!.Value]);
    }

    [Fact]
    public void Basketball_LoserGetsOnePoint()
    {
        var (tournament, _) = Started(TournamentFormat.League, 2, Modality.Basketball);

        tournament.RegisterResult(tournament.Fixtures[0].Id, 80, 79);

        Assert.Equal([2, 1], tournament.StandingsOf(null).Select(l => l.Points));
    }

    [Fact]
    public void Public_PeopleAskToEnter_AndOnlyTheAcceptedOnesArePutInTheDraw()
    {
        var tournament = Open(TournamentKind.Individual);
        var ana = tournament.Enter(Ana, null);
        var bia = tournament.Enter(Bia, null);
        tournament.Enter(Caio, null);
        var guest = tournament.AddCompetitor("Zeca");
        Assert.Equal((EntrantStatus.Accepted, EntrantStatus.Requested), (ana.Status, bia.Status));
        Assert.Throws<DomainException>(() => tournament.Enter(Bia, null));
        Assert.Throws<DomainException>(() => tournament.AddCompetitor("zeca"));

        tournament.AcceptRequest(bia.Id);
        tournament.Start([.. tournament.Competitors.Select(e => e.Id)]);

        Assert.Equal([ana.Id, bia.Id, guest.Id], tournament.Entrants.Select(e => e.Id));
        Assert.Equal(3, tournament.Fixtures.Count);
    }

    [Fact]
    public void Private_OnlyTheInvitedEnter_AndAnInvitationAcceptsAPendingRequest()
    {
        var tournament = Open(TournamentKind.Individual, isPublic: false);
        Assert.Throws<DomainException>(() => tournament.Enter(Bia, null));
        tournament.InvitePerson(Bia);
        Assert.Throws<DomainException>(() => tournament.InvitePerson(Bia));
        Assert.Equal(EntrantStatus.Accepted, tournament.Enter(Bia, null).Status);

        var open = Open(TournamentKind.Individual);
        open.Enter(Bia, null);
        open.InvitePerson(Bia);
        Assert.Equal(EntrantStatus.Accepted, open.FindByPerson(Bia)!.Status);
    }

    [Fact]
    public void Teams_NobodyPlaysForTwo_AndTheSheetKeepsWhoStays()
    {
        var tournament = Open(TournamentKind.Teams);
        Assert.Throws<DomainException>(() => tournament.Enter(Bia, null));
        tournament = Open(TournamentKind.Teams);
        var team = tournament.Enter(Bia, new TeamSheet("Raios", "#15803d", [Bia, Caio], ["Zeca", "zeca", "Davi"]));
        Assert.Equal("#15803D", team.Color);
        Assert.Equal(4, tournament.PlayersOf(team.Id).Count());
        Assert.Throws<DomainException>(() => tournament.AddTeam(Sheet("Trovões", Caio)));

        var before = tournament.PlayersOf(team.Id).Single(p => p.PersonId == Caio).Id;
        tournament.UpdateTeam(team.Id, new TeamSheet("Raios FC", "#15803D", [Caio], ["Davi"]));

        Assert.Equal(before, tournament.PlayersOf(team.Id).Single(p => p.PersonId == Caio).Id);
        Assert.Equal([null, "Davi"], tournament.PlayersOf(team.Id).Select(p => p.Name).Order());
        tournament.RemoveEntrant(team.Id);
        Assert.Empty(tournament.Players);
    }

    [Fact]
    public void Clubs_AreInvitedOrAsk_AndPeopleDoNotEnterAlone()
    {
        var (home, away) = (Guid.NewGuid(), Guid.NewGuid());
        var tournament = Open(TournamentKind.Clubs);
        tournament.InviteClub(home);

        Assert.Equal(EntrantStatus.Accepted, tournament.EnterClub(home, Bia).Status);
        Assert.Equal(EntrantStatus.Requested, tournament.EnterClub(away, Caio).Status);
        Assert.Throws<DomainException>(() => tournament.Enter(Bia, null));
        Assert.Throws<DomainException>(() => tournament.InvitePerson(Bia));
    }

    [Fact]
    public void OtherSport_NeedsItsName_AndTheCreatorSaysIfItHasDraws()
    {
        Assert.Throws<DomainException>(() => Tournament.CreateOpen(Ana, TournamentKind.Individual, null, " ", Settings()));
        var tournament = Tournament.CreateOpen(Ana, TournamentKind.Individual, null, "Tênis", Settings(allowsDraw: false));
        tournament.AddCompetitor("Zeca");
        tournament.AddCompetitor("Davi");
        tournament.Start([.. tournament.Competitors.Select(e => e.Id)]);

        Assert.Throws<DomainException>(() => tournament.RegisterResult(tournament.Fixtures[0].Id, 1, 1));
        tournament.RegisterResult(tournament.Fixtures[0].Id, 2, 1);
        Assert.Equal(TournamentStatus.Finished, tournament.Status);
    }

    [Fact]
    public void Organizers_AnyNumber_ButTheCreatorStays()
    {
        var tournament = Open(TournamentKind.Teams);
        tournament.AddOrganizer(Bia);
        tournament.AddOrganizer(Caio);
        Assert.Throws<DomainException>(() => tournament.AddOrganizer(Bia));

        tournament.RemoveOrganizer(Bia);

        Assert.Throws<DomainException>(() => tournament.RemoveOrganizer(Ana));
        Assert.Equal([Ana, Caio], tournament.Organizers.Select(o => o.PersonId));
    }

    [Fact]
    public void Internal_BelongsToTheClub_AndNeverOpens()
    {
        var club = Club.Create(new ClubProfile("Aurora", "Aurora", ["#166534"], "BR", null, [Modality.Futsal], true), Ana);
        Assert.Throws<DomainException>(() => Tournament.CreateInternal(club, Modality.Basketball, Settings()));
        var tournament = Tournament.CreateInternal(club, Modality.Futsal, Settings(isPublic: true));

        Assert.False(tournament.IsPublic);
        Assert.Throws<DomainException>(() => tournament.Enter(Bia, Sheet("Raios", Bia)));
        Assert.Throws<DomainException>(() => tournament.InviteClub(Guid.NewGuid()));
        Assert.Throws<DomainException>(() => tournament.AddOrganizer(Bia));
        tournament.AddTeam(Sheet("Titulares", Ana, Bia));
        tournament.AddTeam(Sheet("Reservas", Caio));
        Assert.Equal(2, tournament.Competitors.Count());
    }
}
