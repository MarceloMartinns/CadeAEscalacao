using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Domain.Tests;

public sealed class GameDayTests
{
    private static readonly DateOnly Date = new(2026, 12, 20);
    private static readonly Dictionary<Guid, int> NoHistory = [];

    /// <summary>Campeonato 3 x 3 com seis mensalistas em três duplas: (0,1), (2,3), (4,5).</summary>
    private static (Club Club, Championship Championship, Guid[] Regulars) ThreeASide(SubstitutePolicy? policy = null)
    {
        var regulars = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
        var club = TestClub.WithRegulars(regulars);
        var championship = Championship.Create(club, Modality.Futsal, new ChampionshipSettings(
            "Futebol de domingo", 3, DayOfWeek.Sunday, null, null, ScoringRule.Default, policy ?? new(SubstituteOrder.SignUp)));
        championship.AddSeason("2026", new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 31));
        championship.CreatePair(club, regulars[0], regulars[1]);
        championship.CreatePair(club, regulars[2], regulars[3]);
        championship.CreatePair(club, regulars[4], regulars[5]);
        return (club, championship, regulars);
    }

    /// <summary>Abre a lista com o professor indicado pelo rodízio.</summary>
    private static GameDay Open(Club club, Championship championship, DateOnly date, HashSet<Guid> absent) => GameDay.Open(
        club, championship, date, absent, championship.CoachRotation.First(id => !absent.Contains(id)));

    private static Guid EntryOf(GameDay day, Guid personId) => day.FindByPerson(personId)!.Id;

    private static void AssignEvenly(GameDay day)
    {
        var others = day.Entries
            .Where(e => e.IsPlaying && e.Id != day.CoachEntryId && e.Id != day.PartnerEntryId).Select(e => e.Id).ToList();
        day.AssignSides([.. others.Take(others.Count / 2)], [.. others.Skip(others.Count / 2)]);
    }

    private static GameDay Finished(Championship championship, DateOnly date, params Guid[] players) => GameDay.Import(
        championship, date, players.Select((id, i) => new ImportedPlayer(id, PlayerKind.Regular, i % 2 == 0 ? Side.A : Side.B)), null, 1, null);

    [Fact]
    public void Open_PutsEveryRegularOnTheListExceptTheAbsentOnes()
    {
        var (club, championship, regulars) = ThreeASide();

        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[0] });

        var spots = day.Allocate(championship.Substitutes, NoHistory);
        Assert.Equal(5, spots.Playing.Count);
        Assert.Equal(1, spots.OpenSpots);
        Assert.True(day.FindByPerson(regulars[0])!.IsOut);
    }

    [Fact]
    public void Allocate_SubstituteOnlyPlaysWhenARegularLeaves()
    {
        var (club, championship, regulars) = ThreeASide();
        var substitute = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.SignUp(club, championship, substitute);
        Assert.Equal(substitute, Assert.Single(day.Allocate(championship.Substitutes, NoHistory).Waiting).PersonId);

        day.Withdraw(EntryOf(day, regulars[3]), new DateOnly(2026, 12, 1));

        Assert.Contains(day.Allocate(championship.Substitutes, NoHistory).Playing, e => e.PersonId == substitute);
    }

    [Fact]
    public void Allocate_BySignUp_FirstNameOnTheListGetsTheSpot()
    {
        var (club, championship, regulars) = ThreeASide();
        var first = club.Add(PlayerKind.FixedSubstitute);
        var second = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[0] });
        day.SignUp(club, championship, first);
        day.SignUp(club, championship, second);

        var spots = day.Allocate(championship.Substitutes, new Dictionary<Guid, int> { [second] = 10 });

        Assert.Contains(spots.Playing, e => e.PersonId == first);
        Assert.Equal(second, Assert.Single(spots.Waiting).PersonId);
    }

    [Fact]
    public void Allocate_ByRecentAppearances_WhoPlayedMoreGetsTheSpot()
    {
        var (club, championship, regulars) = ThreeASide(new(SubstituteOrder.RecentAppearances));
        var first = club.Add(PlayerKind.FixedSubstitute);
        var second = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[0] });
        day.SignUp(club, championship, first);
        day.SignUp(club, championship, second);

        var spots = day.Allocate(championship.Substitutes, new Dictionary<Guid, int> { [first] = 2, [second] = 4 });

        Assert.Contains(spots.Playing, e => e.PersonId == second);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Allocate_FixedSubstitutesGoFirstOnlyWhenThePolicySaysSo(bool fixedFirst)
    {
        var (club, championship, regulars) = ThreeASide(new(SubstituteOrder.SignUp, fixedFirst));
        var occasional = club.Add(PlayerKind.OccasionalSubstitute);
        var fixedSubstitute = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[0] });
        day.SignUp(club, championship, occasional);
        day.SignUp(club, championship, fixedSubstitute);

        var waiting = Assert.Single(day.Allocate(championship.Substitutes, NoHistory).Waiting);

        Assert.Equal(fixedFirst ? occasional : fixedSubstitute, waiting.PersonId);
    }

    [Fact]
    public void SignUp_RegularWhoLeftComesBackWithoutAReservedSpot()
    {
        var (club, championship, regulars) = ThreeASide();
        var substitute = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.Withdraw(EntryOf(day, regulars[0]), new DateOnly(2026, 12, 1));
        day.SignUp(club, championship, substitute);

        day.SignUp(club, championship, regulars[0]);

        Assert.Equal(regulars[0], Assert.Single(day.Allocate(championship.Substitutes, NoHistory).Waiting).PersonId);
    }

    [Fact]
    public void Open_SetsTheCoachAndTheUsualPartner()
    {
        var (club, championship, regulars) = ThreeASide();

        var day = GameDay.Open(club, championship, Date, new HashSet<Guid>(), regulars[3]);
        var alone = GameDay.Open(club, championship, Date, new HashSet<Guid> { regulars[2] }, regulars[3]);

        Assert.Equal((EntryOf(day, regulars[3]), EntryOf(day, regulars[2])), (day.CoachEntryId!.Value, day.PartnerEntryId!.Value));
        Assert.Null(alone.PartnerEntryId);
        Assert.Throws<DomainException>(() => GameDay.Open(club, championship, Date, new HashSet<Guid> { regulars[3] }, regulars[3]));
        Assert.Throws<DomainException>(() => GameDay.Open(club, championship, Date, new HashSet<Guid>(), Guid.NewGuid()));
    }

    [Fact]
    public void OpenList_CoachAndPartnerFollowWhoLeavesAndComesBack()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = GameDay.Open(club, championship, Date, new HashSet<Guid>(), regulars[2]);

        day.Withdraw(EntryOf(day, regulars[3]), new DateOnly(2026, 12, 1));
        Assert.Null(day.PartnerEntryId);
        day.SignUp(club, championship, regulars[3]);
        Assert.Equal(EntryOf(day, regulars[3]), day.PartnerEntryId);

        day.Withdraw(EntryOf(day, regulars[2]), new DateOnly(2026, 12, 1));
        Assert.Null(day.CoachEntryId);
        Assert.Null(day.PartnerEntryId);
    }

    [Fact]
    public void FollowMembers_NewRegularsAndPairsEnterTheOpenGame_WithoutChangingWhatWasChosen()
    {
        var (club, championship, regulars) = ThreeASide();
        club.RemoveMember(regulars[1]);
        championship.FollowMembers(club);
        var day = GameDay.Open(club, championship, Date, new HashSet<Guid> { regulars[5] }, regulars[0]);
        club.AddMember(regulars[1]);
        championship.FollowMembers(club);
        championship.CreatePair(club, regulars[0], regulars[1]);
        var substitute = club.Add(PlayerKind.FixedSubstitute);

        day.FollowMembers(club, championship);

        Assert.Equal(EntryOf(day, regulars[1]), day.PartnerEntryId);
        Assert.True(day.FindByPerson(regulars[1])!.HasReservedSpot);
        Assert.True(day.FindByPerson(regulars[5])!.IsOut);
        Assert.Null(day.FindByPerson(substitute));

        day.SetPartnerOfTheDay(EntryOf(day, regulars[2]));
        day.FollowMembers(club, championship);
        Assert.Equal(EntryOf(day, regulars[2]), day.PartnerEntryId);
    }

    [Fact]
    public void FollowMembers_WithTheListClosed_OnlyFillsAMissingPartner()
    {
        var (club, championship, regulars) = ThreeASide();
        championship.DissolvePair(championship.Pairs[0].Id);
        var day = GameDay.Open(club, championship, Date, new HashSet<Guid>(), regulars[0]);
        day.CloseList(championship, NoHistory);
        var late = club.Add(PlayerKind.Regular);
        championship.CreatePair(club, regulars[0], regulars[1]);

        day.FollowMembers(club, championship);

        Assert.Equal(EntryOf(day, regulars[1]), day.PartnerEntryId);
        Assert.Null(day.FindByPerson(late));
    }

    [Fact]
    public void CloseList_KeepsTheChosenCoachAndPartner()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = GameDay.Open(club, championship, Date, new HashSet<Guid>(), regulars[4]);
        day.SetPartnerOfTheDay(EntryOf(day, regulars[0]));
        Assert.Equal(GameDayStatus.ListOpen, day.Status);

        day.CloseList(championship, NoHistory);
        day.ReopenList();

        Assert.Equal((EntryOf(day, regulars[4]), EntryOf(day, regulars[0])), (day.CoachEntryId!.Value, day.PartnerEntryId!.Value));
    }

    [Fact]
    public void CloseList_FirstPresentInTheRotationCoachesWithTheirPair()
    {
        var (club, championship, regulars) = ThreeASide();
        club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[0] });

        day.CloseList(championship, NoHistory);

        // O primeiro da fila faltou: escala o segundo, que está sem a dupla.
        Assert.Equal(EntryOf(day, regulars[1]), day.CoachEntryId);
        Assert.Null(day.PartnerEntryId);

        day.SetPartnerOfTheDay(EntryOf(day, regulars[4]));
        Assert.Equal(EntryOf(day, regulars[4]), day.PartnerEntryId);
    }

    [Fact]
    public void AssignSides_CoachAndPartnerStayOutUntilThePartnerChooses()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.CloseList(championship, NoHistory);

        AssignEvenly(day);
        Assert.Null(day.FindByPerson(regulars[0])!.Side);
        Assert.Null(day.FindByPerson(regulars[1])!.Side);

        day.ChooseSide(championship, Side.B);

        Assert.Equal(GameDayStatus.LineupReady, day.Status);
        Assert.Equal(Side.A, day.FindByPerson(regulars[0])!.Side);
        Assert.Equal(Side.B, day.FindByPerson(regulars[1])!.Side);
        Assert.Equal(3, day.Entries.Count(e => e.Side == Side.A));
        Assert.Equal(regulars[0], championship.CoachRotation[^1]);
    }

    [Fact]
    public void Open_OutsideTheSeason_Throws()
    {
        var (club, championship, _) = ThreeASide();

        Open(club, championship, new DateOnly(2027, 1, 31), []);
        Assert.Throws<DomainException>(() => Open(club, championship, new DateOnly(2027, 2, 1), []));
    }

    [Fact]
    public void Reschedule_ChangesOnlyTheDate_InsideTheSeason()
    {
        var (club, championship, _) = ThreeASide();
        var day = Open(club, championship, Date, []);
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        var sides = day.Entries.Select(e => e.Side).ToList();

        day.Reschedule(championship, new DateOnly(2026, 12, 27));

        Assert.Equal(new DateOnly(2026, 12, 27), day.Date);
        Assert.Equal(GameDayStatus.WaitingPartnerChoice, day.Status);
        Assert.Equal(sides, day.Entries.Select(e => e.Side));
        Assert.Throws<DomainException>(() => day.Reschedule(championship, new DateOnly(2027, 2, 1)));
        Assert.Equal(new DateOnly(2026, 12, 27), day.Date);
    }

    [Fact]
    public void Reschedule_CancelledGame_Throws()
    {
        var (club, championship, _) = ThreeASide();
        var day = Open(club, championship, Date, []);
        day.Cancel();

        Assert.Throws<DomainException>(() => day.Reschedule(championship, new DateOnly(2026, 12, 27)));
    }

    [Fact]
    public void AssignSides_WithTheLineupReady_KeepsCoachAndPartnerWhereTheyAre()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = Open(club, championship, Date, []);
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.B);
        Guid[] others = [.. regulars.Skip(2).Select(id => EntryOf(day, id))];

        day.AssignSides([others[0], others[3]], [others[1], others[2]]);

        Assert.Equal(GameDayStatus.LineupReady, day.Status);
        Assert.Equal(
            [Side.A, Side.B, Side.A, Side.B, Side.B, Side.A], regulars.Select(id => day.FindByPerson(id)!.Side!.Value));
        Assert.Throws<DomainException>(() => day.AssignSides([.. others.Take(3)], [others[3]]));
        day.RegisterResult(championship.Modality, 1, 0);
        Assert.Throws<DomainException>(() => day.AssignSides([.. others.Take(2)], [.. others.Skip(2)]));
    }

    [Fact]
    public void AssignSides_WithTheCoachReplaced_CountsTheWholeTeams()
    {
        var (club, championship, regulars) = ThreeASide();
        var substitute = club.Add(PlayerKind.FixedSubstitute);
        var day = Open(club, championship, Date, []);
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.B);
        day.ReplacePlayer(club, EntryOf(day, regulars[0]), substitute, Date);
        Guid[] others = [.. regulars.Skip(2).Append(substitute).Select(id => EntryOf(day, id))];

        Assert.Throws<DomainException>(() => day.AssignSides([.. others.Take(2)], [.. others.Skip(2)]));
        day.AssignSides([.. others.Take(3)], [.. others.Skip(3)]);

        Assert.Equal(3, day.Entries.Count(e => e.Side == Side.A));
    }

    [Fact]
    public void AssignSides_WithTheCoachIncluded_Throws()
    {
        var (club, championship, _) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.CloseList(championship, NoHistory);
        var everyone = day.Entries.Select(e => e.Id).ToList();

        Assert.Throws<DomainException>(() => day.AssignSides([.. everyone.Take(3)], [.. everyone.Skip(3)]));
    }

    [Fact]
    public void AssignSides_Unbalanced_Throws()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.CloseList(championship, NoHistory);

        Assert.Throws<DomainException>(() => day.AssignSides(
            [EntryOf(day, regulars[2]), EntryOf(day, regulars[3]), EntryOf(day, regulars[4])], [EntryOf(day, regulars[5])]));
    }

    [Fact]
    public void ReplacePlayer_NewPlayerTakesTheSameSide()
    {
        var (club, championship, regulars) = ThreeASide();
        var substitute = club.Add(PlayerKind.OccasionalSubstitute);
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.A);
        var side = day.FindByPerson(regulars[2])!.Side;

        day.ReplacePlayer(club, EntryOf(day, regulars[2]), substitute, Date);

        Assert.Equal(side, day.FindByPerson(substitute)!.Side);
        Assert.False(day.FindByPerson(regulars[2])!.IsPlaying);
    }

    [Fact]
    public void HiredGoalkeeper_PlaysButStaysOutOfTheRanking()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[5] });
        day.AddHiredGoalkeeper();
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.A);

        day.RegisterResult(championship.Modality, 4, 2);

        Assert.Equal(6, day.Entries.Count(e => e.IsPlaying));
        Assert.Equal(5, IndividualRanking.Calculate(championship.Scoring, RankingRule.Default, [day]).Count);
    }

    [Fact]
    public void RegisterResult_WithStats_FitsTheScoreAndIsReplacedByTheCorrection()
    {
        var (club, championship, regulars) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid> { regulars[5] });
        day.AddHiredGoalkeeper();
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.A);
        var (a, b) = (day.Entries.First(e => e.Side == Side.A), day.Entries.First(e => e.Side == Side.B));
        var keeper = day.Entries.Single(e => e.PersonId is null);
        var away = day.Entries.Single(e => e.IsOut);
        void Score(Modality modality, params PlayerStats[] stats) => day.RegisterResult(modality, 4, 1, stats);

        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(b.Id, 2)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(a.Id, -1)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(a.Id, 1), new PlayerStats(a.Id, 1)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(away.Id, 1)));
        Assert.Throws<DomainException>(() => Score(Modality.Basketball, new PlayerStats(a.Id, 1)));
        // Assistência: não passa do placar e ninguém dá para o próprio gol.
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(b.Id, Assists: 2)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(a.Id, 3, Assists: 2)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(a.Id, YellowCards: 3)));
        Assert.Throws<DomainException>(() => Score(Modality.Futsal, new PlayerStats(a.Id, RedCards: 2)));
        Assert.Throws<DomainException>(() => Score(Modality.Volleyball, new PlayerStats(a.Id, YellowCards: 1)));
        Assert.Equal(GameDayStatus.LineupReady, day.Status);

        // Cartão não depende do placar, e a correção troca tudo.
        Score(Modality.Futsal, new PlayerStats(a.Id, 3, 1), new PlayerStats(b.Id, YellowCards: 2, RedCards: 1));
        Assert.Equal((3, 1, 0, 0), (a.Goals, a.Assists, a.YellowCards, a.RedCards));
        Assert.Equal((0, 0, 2, 1), (b.Goals, b.Assists, b.YellowCards, b.RedCards));

        // Sobra um gol sem autor no time A: é permitido.
        Score(Modality.Futsal, new PlayerStats(a.Id, 3), new PlayerStats(b.Id, 1));
        Assert.Equal((3, 1), (a.Goals, b.Goals));
        Assert.Equal((0, 0, 0), (a.Assists, b.YellowCards, b.RedCards));

        // Goleiro de aluguel também marca.
        Score(Modality.Futsal, new PlayerStats(keeper.Id, 1));
        Assert.Equal(1, day.Entries.Sum(e => e.Goals));
        Assert.Equal(1, keeper.Goals);
    }

    [Fact]
    public void RegisterResult_DrawInVolleyball_Throws()
    {
        var (club, championship, _) = ThreeASide();
        var day = Open(club, championship, Date, new HashSet<Guid>());
        day.CloseList(championship, NoHistory);
        AssignEvenly(day);
        day.ChooseSide(championship, Side.A);

        Assert.Throws<DomainException>(() => day.RegisterResult(Modality.Volleyball, 2, 2));
    }

    /// <summary>Jogos em que o primeiro da lista vence o segundo, o terceiro vence o quarto e assim por diante.</summary>
    private static IReadOnlyList<RankingLine> RankBy(RankingRule rule, params GameDay[] days) =>
        IndividualRanking.Calculate(ScoringRule.Default, rule, days);

    [Fact]
    public void Ranking_FullTie_SharesThePlace_AndTheNextOneSkips()
    {
        var (_, championship, regulars) = ThreeASide();
        var (a, b, c, d) = (regulars[0], regulars[1], regulars[2], regulars[3]);
        // a e c vencem; b e d perdem pelo mesmo saldo.
        var ranking = RankBy(RankingRule.Default, Finished(championship, Date, a, b, c, d));

        Assert.Equal([1, 1, 3, 3], ranking.Select(l => l.Place));
        Assert.Equivalent(new[] { a, c }, ranking.Take(2).Select(l => l.PersonId), strict: true);
    }

    [Fact]
    public void Ranking_FollowsTheOrderOfTheCriteria()
    {
        var (_, championship, regulars) = ThreeASide();
        var (a, b, c) = (regulars[0], regulars[1], regulars[2]);
        // a: 2 vitórias em 4 jogos. b: 1 vitória em 3. c: 1 vitória em 1.
        GameDay[] days =
        [
            Finished(championship, Date, a, b),
            Finished(championship, Date.AddDays(7), a, b),
            Finished(championship, Date.AddDays(14), b, a),
            Finished(championship, Date.AddDays(21), c, a),
        ];
        Guid[] OrderBy(int minimumGames, params RankingCriterion[] criteria) => [.. RankBy(new(criteria, minimumGames), days).Select(l => l.PersonId)];

        Assert.Equal([a, b, c], OrderBy(5, RankingCriterion.Points, RankingCriterion.Games));
        Assert.Equal([a, c, b], OrderBy(5, RankingCriterion.Points, RankingCriterion.Losses));
        Assert.Equal([c, b, a], OrderBy(5, RankingCriterion.LastWin));
        Assert.Equal([c, a, b], OrderBy(1, RankingCriterion.Performance));
        // Com o mínimo, os 100% de um jogo só não lideram.
        Assert.Equal([a, b, c], OrderBy(3, RankingCriterion.Performance));
    }

    [Fact]
    public void Season_RankingRule_ChangesOnlyBeforeItStarts()
    {
        var (_, championship, _) = ThreeASide();
        var (start, end) = (new DateOnly(2027, 2, 1), new DateOnly(2027, 6, 30));
        championship.AddSeason("2027", start, end);
        var season = championship.Seasons.Single(s => s.StartsOn == start);
        Assert.Equal(RankingRule.Default, season.Ranking);
        var rule = new RankingRule([RankingCriterion.Performance, RankingCriterion.Points], 8);
        void Update(DateOnly today, RankingRule? ranking, DateOnly? startsOn = null) =>
            championship.UpdateSeason(season.Id, "2027", startsOn ?? start, end, ranking, today);

        Update(start.AddDays(-1), rule);
        Assert.Equal(rule, season.Ranking);

        // No dia em que começa, já não muda. Nome e fim continuam editáveis, e empurrar o início não destrava.
        Assert.Throws<DomainException>(() => Update(start, RankingRule.Default));
        Assert.Throws<DomainException>(() => Update(start, rule with { MinimumGames = 3 }));
        Assert.Throws<DomainException>(() => Update(start, null, start.AddDays(10)));
        Update(start, new([.. rule.Criteria], 8));
        Update(start, null);
        Assert.Equal(rule, season.Ranking);
    }

    [Fact]
    public void Season_InvalidRankingRule_Throws()
    {
        var (_, championship, _) = ThreeASide();
        void Add(RankingRule rule) => championship.AddSeason("2027", new DateOnly(2027, 2, 1), new DateOnly(2027, 6, 30), rule);

        Assert.Throws<DomainException>(() => Add(new([])));
        Assert.Throws<DomainException>(() => Add(new([RankingCriterion.Points, RankingCriterion.Points])));
        Assert.Throws<DomainException>(() => Add(new([RankingCriterion.Performance], 0)));
    }

    [Fact]
    public void Ranking_LastWin_BreaksTheTie_WhenChosen()
    {
        var (_, championship, regulars) = ThreeASide();
        var (a, b, c, d) = (regulars[0], regulars[1], regulars[2], regulars[3]);
        // a e d empatam em pontos, jogos e saldo, mas d venceu por último. c tem os mesmos pontos com menos jogos.
        GameDay[] days = [Finished(championship, Date, a, b, c, d), Finished(championship, Date.AddDays(7), d, a)];
        var ranking = RankBy(new([.. RankingRule.Default.Criteria, RankingCriterion.LastWin]), days);

        Assert.Equal([d, a, c, b], ranking.Select(l => l.PersonId));
        Assert.Equal(50m, ranking[0].Performance);
    }

    [Fact]
    public void Ranking_RecentResults_BringsTheLastFiveFromOldestToNewest()
    {
        var (_, championship, regulars) = ThreeASide();
        var (a, b) = (regulars[0], regulars[1]);
        // Primeiro da lista vence. O jogo mais antigo fica de fora, mesmo com os jogos fora de ordem.
        var ranking = IndividualRanking.Calculate(ScoringRule.Default, RankingRule.Default,
        [
            Finished(championship, Date.AddDays(35), b, a),
            Finished(championship, Date, b, a),
            .. Enumerable.Range(1, 4).Select(i => Finished(championship, Date.AddDays(7 * i), a, b)),
        ]);

        var recent = ranking.Single(l => l.PersonId == a).RecentResults;

        Assert.Equal([.. Enumerable.Range(1, 5).Select(i => Date.AddDays(7 * i))], recent.Select(r => r.Date));
        Assert.Equal([GameOutcome.Win, GameOutcome.Win, GameOutcome.Win, GameOutcome.Win, GameOutcome.Loss], recent.Select(r => r.Outcome));
    }

    [Fact]
    public void Ranking_RecentResults_AreTheLastGamesOfTheChampionship_EmptyForWhoMissedThem()
    {
        var (_, championship, regulars) = ThreeASide();
        var (a, b, c) = (regulars[0], regulars[1], regulars[2]);
        // c só venceu o primeiro jogo, que já saiu dos cinco últimos, e perdeu o terceiro.
        var ranking = IndividualRanking.Calculate(ScoringRule.Default, RankingRule.Default,
        [
            Finished(championship, Date, c, b),
            Finished(championship, Date.AddDays(7), a, b),
            Finished(championship, Date.AddDays(14), a, c),
            .. Enumerable.Range(3, 3).Select(i => Finished(championship, Date.AddDays(7 * i), a, b)),
        ]);

        var recent = ranking.Single(l => l.PersonId == c).RecentResults;

        Assert.Equal([.. Enumerable.Range(1, 5).Select(i => Date.AddDays(7 * i))], recent.Select(r => r.Date));
        Assert.Equal([null, GameOutcome.Loss, null, null, null], recent.Select(r => r.Outcome));
    }

    [Fact]
    public void Ballot_MostVoted_ReturnsEveryoneTiedAtTheTop()
    {
        var (_, championship, regulars) = ThreeASide();
        var day = Finished(championship, Date, regulars[0], regulars[1], regulars[2]);
        var entries = regulars.Take(3).Select(id => EntryOf(day, id)).ToArray();
        GameBallot Vote(int voter, int best) => GameBallot.Cast(day, entries[voter], new Dictionary<Guid, int>(), entries[best], null);
        GameBallot[] ballots = [Vote(0, 1), Vote(1, 2)];

        var tied = GameBallot.MostVoted(ballots, b => b.BestEntryId);
        var winner = GameBallot.MostVoted([.. ballots, Vote(2, 1)], b => b.BestEntryId);
        var nobody = GameBallot.MostVoted(ballots, b => b.WorstEntryId);

        Assert.Equal([entries[1], entries[2]], tied.EntryIds);
        Assert.Equal(1, tied.Votes);
        Assert.Equal((entries[1], 2), (Assert.Single(winner.EntryIds), winner.Votes));
        Assert.Empty(nobody.EntryIds);
    }

    [Fact]
    public void Ballot_RejectsInvalidVotes()
    {
        var (_, championship, regulars) = ThreeASide();
        var day = Finished(championship, Date, regulars[0], regulars[1]);
        var (voter, other) = (EntryOf(day, regulars[0]), EntryOf(day, regulars[1]));
        void Rejects(Dictionary<Guid, int> scores, Guid? best, Guid? worst) =>
            Assert.Throws<DomainException>(() => GameBallot.Cast(day, voter, scores, best, worst));

        Rejects([], null, null);
        Rejects(new() { [voter] = 5 }, null, null);
        Rejects([], voter, null);
        Rejects([], null, voter);
        Rejects([], other, other);
        Rejects(new() { [other] = 0 }, null, null);
        Rejects(new() { [other] = 6 }, null, null);
        Rejects(new() { [Guid.NewGuid()] = 3 }, null, null);
    }

    [Fact]
    public void Ballot_OnlyAfterTheGameEnds_AndClosesOnTheNextGame()
    {
        var (club, championship, regulars) = ThreeASide();
        var open = Open(club, championship, Date.AddDays(14), new HashSet<Guid>());
        Assert.Throws<DomainException>(() => GameBallot.Cast(
            open, EntryOf(open, regulars[0]), new Dictionary<Guid, int>(), EntryOf(open, regulars[1]), null));

        var cancelled = Open(club, championship, Date.AddDays(7), new HashSet<Guid>());
        cancelled.Cancel();
        var day = Finished(championship, Date, regulars[0], regulars[1]);

        Assert.Equal(Date.AddDays(14), GameBallot.ClosesOn(day, [day, cancelled, open]));
        Assert.Null(GameBallot.ClosesOn(open, [day, cancelled, open]));
    }

    [Fact]
    public void Ranking_RecentResults_TiedGameIsADraw()
    {
        var (_, championship, regulars) = ThreeASide();
        var day = GameDay.Import(championship, Date, [new ImportedPlayer(regulars[0], PlayerKind.Regular, Side.A)], null, 0, null);

        var line = Assert.Single(IndividualRanking.Calculate(ScoringRule.Default, RankingRule.Default, [day]));

        Assert.Equal(GameOutcome.Draw, Assert.Single(line.RecentResults).Outcome);
    }

    [Fact]
    public void RecentAppearances_CountsOnlyTheLastGames()
    {
        var (_, championship, regulars) = ThreeASide();
        GameDay[] days = [.. Enumerable.Range(0, 3).Select(i => Finished(championship, Date.AddDays(7 * i), regulars[0], regulars[i + 1]))];

        var recent = IndividualRanking.RecentAppearances(days, 2);

        Assert.Equal(2, recent[regulars[0]]);
        Assert.False(recent.ContainsKey(regulars[1]));
    }
}
