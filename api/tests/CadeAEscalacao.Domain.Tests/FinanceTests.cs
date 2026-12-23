using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Domain.Tests;

public sealed class FinanceTests
{
    private static readonly DateOnly Sunday = new(2026, 12, 20);

    private static (Championship Championship, Guid[] Regulars, Guid Guest) Roster()
    {
        var championship = Championship.Create(Guid.NewGuid(), Modality.Futsal, new ChampionshipSettings(
            "Domingo", 3, DayOfWeek.Sunday, null, null, ScoringRule.Default, new(SubstituteOrder.SignUp)));
        championship.AddSeason("2026", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        var regulars = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
        foreach (var id in regulars)
        {
            championship.AddPlayer(id, PlayerKind.Regular);
        }

        championship.CreatePair(regulars[0], regulars[1]);
        var guest = Guid.NewGuid();
        championship.AddPlayer(guest, PlayerKind.OccasionalSubstitute);
        return (championship, regulars, guest);
    }

    private static ChampionshipBilling Billing(Championship championship) =>
        ChampionshipBilling.Create(championship, new DateOnly(2026, 12, 1), noticeDays: 2, regular: 13, guest: 15);

    /// <summary>Jogo encerrado em que o mensalista 5 saiu no dia informado e o avulso entrou no lugar.</summary>
    private static GameDay Played(Championship championship, Guid[] regulars, Guid guest, DateOnly leftOn)
    {
        var day = GameDay.Open(championship, Sunday, new HashSet<Guid>(), regulars[0]);
        day.Withdraw(day.FindByPerson(regulars[5])!.Id, leftOn);
        day.SignUp(championship, guest);
        day.CloseList(championship, new Dictionary<Guid, int>());
        var others = day.Entries.Where(e => e.IsPlaying && e.Id != day.CoachEntryId && e.Id != day.PartnerEntryId).Select(e => e.Id).ToList();
        day.AssignSides([.. others.Take(2)], [.. others.Skip(2)]);
        day.ChooseSide(championship, Side.A);
        day.RegisterResult(Modality.Futsal, 2, 1);
        return day;
    }

    [Theory]
    [InlineData(18, 0)] // Dois dias antes: avisou no prazo.
    [InlineData(19, 13)] // Véspera: paga.
    [InlineData(20, 13)]
    public void Charges_RegularWhoLeavesLatePays(int leftOnDay, int expected)
    {
        var (championship, regulars, guest) = Roster();
        var day = Played(championship, regulars, guest, new DateOnly(2026, 12, leftOnDay));

        var charges = Billing(championship).ChargesOf(day, championship).ToDictionary(c => c.PersonId);

        Assert.Equal(expected, charges[regulars[5]].Amount);
        Assert.Equal(expected > 0, charges[regulars[5]].IsLate);
        Assert.Equal((13m, true), (charges[regulars[0]].Amount, charges[regulars[0]].IsRegular));
        Assert.Equal((15m, false), (charges[guest].Amount, charges[guest].IsRegular));
    }

    [Fact]
    public void Charges_AbsentSinceTheListOpened_AndPlayerReplacedTwoDaysBefore_DoNotPay()
    {
        var (championship, regulars, guest) = Roster();
        var absent = GameDay.Open(championship, Sunday, new HashSet<Guid> { regulars[5] }, regulars[0]);
        Assert.Null(absent.FindByPerson(regulars[5])!.LeftOn);

        var day = Played(championship, regulars, guest, new DateOnly(2026, 12, 19));
        // Voltar para a lista apaga a saída.
        var back = GameDay.Open(championship, Sunday, new HashSet<Guid>(), regulars[0]);
        back.Withdraw(back.FindByPerson(regulars[4])!.Id, new DateOnly(2026, 12, 19));
        back.SignUp(championship, regulars[4]);
        Assert.Null(back.FindByPerson(regulars[4])!.LeftOn);
        Assert.Equal(new DateOnly(2026, 12, 19), day.FindByPerson(regulars[5])!.LeftOn);
    }

    [Fact]
    public void Decide_BoardOverridesTheRule_AndEmptyGoesBackToIt()
    {
        var (championship, regulars, guest) = Roster();
        var billing = Billing(championship);
        var day = Played(championship, regulars, guest, new DateOnly(2026, 12, 19));

        billing.Decide(day, championship, new Dictionary<Guid, bool> { [regulars[5]] = false, [regulars[0]] = true });

        Assert.Equal(regulars[5], Assert.Single(billing.Overrides).PersonId);
        Assert.True(billing.ChargesOf(day, championship).Single(c => c.PersonId == regulars[5]) is { Amount: 0, IsManual: true });
        billing.Decide(day, championship, new Dictionary<Guid, bool>());
        Assert.Equal(13, billing.ChargesOf(day, championship).Single(c => c.PersonId == regulars[5]).Amount);
        Assert.Throws<DomainException>(() => billing.Decide(day, championship, new Dictionary<Guid, bool> { [Guid.NewGuid()] = true }));
    }

    [Fact]
    public void Charges_CancelledGameIsFreeUnlessTheBoardCharges_AndOpenOrOldGamesDoNotCount()
    {
        var (championship, regulars, _) = Roster();
        var billing = Billing(championship);
        var day = GameDay.Open(championship, Sunday, new HashSet<Guid>(), regulars[0]);
        Assert.Empty(billing.ChargesOf(day, championship));

        day.Cancel();
        Assert.All(billing.ChargesOf(day, championship), c => Assert.Equal(0, c.Amount));
        billing.Decide(day, championship, regulars.ToDictionary(id => id, _ => true));
        Assert.Equal(6 * 13, billing.ChargesOf(day, championship).Sum(c => c.Amount));

        billing.Configure(Sunday.AddDays(1), 2);
        Assert.Empty(billing.ChargesOf(day, championship));
    }

    [Fact]
    public void ChangePrice_KeepsTheOldGames()
    {
        var (championship, _, _) = Roster();
        var billing = Billing(championship);

        billing.ChangePrice(new DateOnly(2026, 12, 15), 14, 16);
        billing.ChangePrice(new DateOnly(2026, 12, 20), 14, 16);

        Assert.Equal(2, billing.Prices.Count);
        Assert.Equal((13m, 14m, 13m), (billing.PriceOn(new(2026, 12, 14)).Regular, billing.PriceOn(new(2026, 12, 15)).Regular, billing.PriceOn(new(2026, 1, 1)).Regular));
        // Corrigir desde o início vale para tudo.
        billing.ChangePrice(new DateOnly(2026, 12, 1), 12, 12);
        Assert.Equal(12, Assert.Single(billing.Prices).Regular);
        Assert.Throws<DomainException>(() => billing.ChangePrice(new DateOnly(2026, 12, 1), 12.345m, 12));
    }

    [Fact]
    public void OpenDebt_PaymentsCoverTheOldestGamesFirst()
    {
        var games = new[] { 6, 13, 20 }.Select(d => (new DateOnly(2026, 12, d), 15m)).ToList();

        var debt = OpenDebt.From(-20, games);
        Assert.Equal([13, 20], debt.Games.Select(g => g.Day));
        Assert.Equal(0, debt.Older);
        Assert.Equal(10, OpenDebt.From(-55, games).Older);
        Assert.Empty(OpenDebt.From(5, games).Games);
    }

    [Fact]
    public void Split_SharesAddUpToTheTotal_AndWhoPaidStaysPaid()
    {
        var (president, bia, caio) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var club = Club.Create(new ClubProfile("Clube de teste", "Teste", ["#166534"], "BR", null, [Modality.Futsal], true), president);
        club.AddMember(bia);
        club.AddMember(caio);

        var split = ExpenseSplit.Create(club, "Churrasco", Sunday, 100, [president, bia, caio]);
        Assert.Equal([33.34m, 33.33m, 33.33m], split.Shares.Select(s => s.Amount));

        split.SetPaid(bia, true);
        split.Change(club, "Churrasco", Sunday, 80, [president, bia]);
        Assert.Equal([(president, 40m, false), (bia, 40m, true)], split.Shares.Select(s => (s.PersonId, s.Amount, s.IsPaid)));
        Assert.Throws<DomainException>(() => split.SetPaid(caio, true));
        Assert.Throws<DomainException>(() => ExpenseSplit.Create(club, "Churrasco", Sunday, 80, [Guid.NewGuid()]));
    }

    [Fact]
    public void Ledger_PaymentIsPositive_AndAdjustmentNeedsAReason()
    {
        var me = Guid.NewGuid();
        var club = Club.Create(new ClubProfile("Clube de teste", "Teste", ["#166534"], "BR", null, [Modality.Futsal], true), me);

        Assert.Throws<DomainException>(() => LedgerEntry.Create(club, me, LedgerKind.Payment, -10, Sunday, null));
        Assert.Throws<DomainException>(() => LedgerEntry.Create(club, me, LedgerKind.Adjustment, -10, Sunday, " "));
        Assert.Throws<DomainException>(() => LedgerEntry.Create(club, me, LedgerKind.GuestGame, 15, Sunday, null));
        Assert.Equal(-65, LedgerEntry.Create(club, me, LedgerKind.Opening, -65, Sunday, null).Amount);
    }
}
