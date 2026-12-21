using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Domain.Tests;

public sealed class TournamentTests
{
    private static readonly Guid Organizer = Guid.NewGuid();

    private static (Tournament Tournament, Guid[] Teams) Started(
        TournamentFormat format, int teams, Modality modality = Modality.Futsal, bool doubleRound = false, int groups = 2, int qualifiers = 2)
    {
        var tournament = Tournament.Create(Organizer, modality, new TournamentSettings(
            "Copa de teste", format, ModalityRules.For(modality).TeamScoring, new DateOnly(2026, 8, 1), new DateOnly(2026, 11, 30), doubleRound, groups, qualifiers));
        var created = Enumerable.Range(1, teams).Select(i => Team.Create(Organizer, $"Equipe {i}", modality, "#6D28D9")).ToList();
        created.ForEach(tournament.RegisterTeam);
        Guid[] ids = [.. created.Select(t => t.Id)];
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
        while (tournament.Fixtures.FirstOrDefault(f => f is { HasResult: false, HomeTeamId: not null, AwayTeamId: not null }) is { } next)
        {
            tournament.RegisterResult(next.Id, 2, 0);
        }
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
        Assert.Equal(12, tournament.Fixtures.Select(f => (f.HomeTeamId, f.AwayTeamId)).Distinct().Count());

        PlayAll(tournament);

        Assert.Equal(TournamentStatus.Finished, tournament.Status);
        Assert.Equal(tournament.StandingsOf(null)[0].TeamId, tournament.ChampionTeamId);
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
        Assert.NotNull(tournament.ChampionTeamId);
    }

    [Fact]
    public void Knockout_DrawNeedsPenaltiesAndTheirWinnerAdvances()
    {
        var (tournament, _) = Started(TournamentFormat.Knockout, 4);
        var semifinal = tournament.Fixtures.First(f => f is { Round: 1, Slot: 0 });
        Assert.Throws<DomainException>(() => tournament.RegisterResult(semifinal.Id, 1, 1));

        tournament.RegisterResult(semifinal.Id, 1, 1, new PenaltyScore(3, 4));

        Assert.Equal(semifinal.AwayTeamId, tournament.Fixtures.Single(f => f.Round == 2).HomeTeamId);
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
        Assert.Equal(first.AwayTeamId, final.HomeTeamId);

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

        var groupOf = tournament.Teams.ToDictionary(t => t.TeamId, t => t.Group);
        Assert.All(
            tournament.Fixtures.Where(f => f is { IsKnockout: true, Round: 1 }),
            f => Assert.NotEqual(groupOf[f.HomeTeamId!.Value], groupOf[f.AwayTeamId!.Value]));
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

        var standings = tournament.StandingsOf(null).ToDictionary(l => l.TeamId, l => l.Points);
        Assert.Equal(homePoints, standings[game.HomeTeamId!.Value]);
        Assert.Equal(awayPoints, standings[game.AwayTeamId!.Value]);
    }

    [Fact]
    public void Basketball_LoserGetsOnePoint()
    {
        var (tournament, _) = Started(TournamentFormat.League, 2, Modality.Basketball);

        tournament.RegisterResult(tournament.Fixtures[0].Id, 80, 79);

        Assert.Equal([2, 1], tournament.StandingsOf(null).Select(l => l.Points));
    }

    [Fact]
    public void RegisterTeam_ClubMustAcceptTheInvitationFirst()
    {
        var guestClub = Guid.NewGuid();
        var tournament = Tournament.Create(Organizer, Modality.Futsal, new("Copa", TournamentFormat.League, ScoringRule.Default, new DateOnly(2026, 8, 1), new DateOnly(2026, 11, 30)));
        var team = Team.Create(guestClub, "Visitantes", Modality.Futsal, "#15803D");
        tournament.Invite(guestClub);
        Assert.Throws<DomainException>(() => tournament.RegisterTeam(team));

        tournament.AnswerInvitation(guestClub, accept: true);
        tournament.RegisterTeam(team);

        Assert.Single(tournament.Teams);
    }

    [Fact]
    public void Friendly_AgainstAnotherClubNeedsAcceptance_ButNotAgainstTheSameClubOrUnregistered()
    {
        var purple = Team.Create(Organizer, "Roxo", Modality.Futsal, "#6D28D9");
        var green = Team.Create(Organizer, "Verde", Modality.Futsal, "#15803D");
        var rival = Team.Create(Guid.NewGuid(), "Rival", Modality.Futsal, "#111111");
        var date = DateTimeOffset.UtcNow;

        Assert.Equal(FriendlyStatus.Scheduled, Friendly.AgainstTeam(purple, green, date, null).Status);
        Assert.Equal(FriendlyStatus.Scheduled, Friendly.AgainstUnregistered(purple, "Time do bairro", date, null).Status);
        var proposed = Friendly.AgainstTeam(purple, rival, date, null);
        Assert.Throws<DomainException>(() => proposed.RegisterResult(1, 0));
        proposed.Answer(accept: true);
        proposed.RegisterResult(1, 0);
        Assert.Equal(FriendlyStatus.Finished, proposed.Status);
    }
}
