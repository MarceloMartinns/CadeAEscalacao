using System.Globalization;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Application.Finance;

/// <param name="PriceFrom">A partir de quando valem os valores, se eles mudaram. Nula: hoje. Na criação, vale o início.</param>
public sealed record BillingRequest(DateOnly StartsOn, int NoticeDays, decimal RegularPrice, decimal GuestPrice, DateOnly? PriceFrom = null);

public sealed record LedgerRequest(Guid PersonId, LedgerKind Kind, decimal Amount, DateOnly Date, string? Note = null);

/// <summary>Jogos que um avulso deve, anotados à mão.</summary>
/// <param name="Amount">Valor de cada jogo.</param>
public sealed record GuestGamesRequest(Guid PersonId, IReadOnlyList<DateOnly> Dates, decimal Amount, string? Note = null);

public sealed record OpeningItem(Guid PersonId, decimal Amount, string? Note = null);

/// <summary>Saldos iniciais de todos. Quem não estiver na lista fica sem saldo inicial.</summary>
public sealed record OpeningRequest(DateOnly Date, IReadOnlyList<OpeningItem> Items);

public sealed record ChargeDecision(Guid PersonId, bool IsCharged);

/// <summary>Quem paga o jogo. Vazio: volta à regra.</summary>
public sealed record GameChargesRequest(IReadOnlyList<ChargeDecision> Charges);

public sealed record SplitRequest(string Title, DateOnly Date, decimal Total, IReadOnlyList<Guid> PersonIds);

public sealed record PaidRequest(bool IsPaid);

/// <param name="RegularPrice">Valores de hoje.</param>
public sealed record BillingDto(DateOnly StartsOn, int NoticeDays, decimal RegularPrice, decimal GuestPrice);

/// <param name="Billing">Nula enquanto a diretoria não liga a cobrança.</param>
public sealed record BilledChampionship(Guid Id, string Name, BillingDto? Billing);

public sealed record SheetGame(Guid Id, DateOnly Date, GameDayStatus Status);

/// <param name="Amount">Zero para quem não paga.</param>
public sealed record SheetCharge(Guid GameDayId, decimal Amount, bool IsLate, bool IsManual);

/// <summary>Um mensalista no mês.</summary>
/// <param name="Opening">Saldo que veio dos meses anteriores.</param>
/// <param name="Adjustments">Acertos lançados no mês.</param>
/// <param name="OtherGames">Jogos do mês em outros campeonatos do clube, que saem do mesmo saldo.</param>
/// <param name="Closing">Saldo no fim do mês, só com os jogos que já aconteceram.</param>
/// <param name="Due">Quanto falta pagar para cobrir o mês, contando os jogos que ainda vão acontecer.</param>
public sealed record SheetRow(
    PersonDto Person, decimal Opening, decimal Paid, decimal Adjustments, decimal OtherGames, IReadOnlyList<SheetCharge> Charges, decimal Closing, decimal Due);

/// <param name="UpcomingGames">Jogos do mês que ainda vão acontecer, pelo dia de jogo do campeonato.</param>
public sealed record MonthSheet(string Month, IReadOnlyList<SheetGame> Games, int UpcomingGames, IReadOnlyList<SheetRow> Rows);

/// <summary>Conta de quem não é mensalista e tem saldo ou dívida hoje.</summary>
/// <param name="OpenGames">Dias dos jogos em aberto.</param>
/// <param name="Older">Parte da dívida que veio do saldo inicial ou de acertos.</param>
public sealed record GuestAccount(PersonDto Person, decimal Balance, IReadOnlyList<DateOnly> OpenGames, decimal Older);

public sealed record ShareDto(PersonDto Person, decimal Amount, bool IsPaid);

/// <param name="People">Quantas pessoas dividem. O membro recebe só a própria parte em <paramref name="Shares"/>.</param>
public sealed record SplitDto(Guid Id, string Title, DateOnly Date, decimal Total, int People, IReadOnlyList<ShareDto> Shares);

/// <summary>Pagamentos do clube. A diretoria recebe tudo; o membro, só o que é dele.</summary>
/// <param name="MyBalance">Meu saldo de hoje.</param>
/// <param name="Sheet">Nula enquanto nenhum campeonato tem cobrança.</param>
/// <param name="RegularIds">Mensalistas de hoje em algum campeonato do clube. Vazio para o membro.</param>
/// <param name="Openings">Saldos iniciais já lançados. Vazio para o membro.</param>
public sealed record ClubFinance(
    bool CanManage,
    decimal MyBalance,
    IReadOnlyList<BilledChampionship> Championships,
    Guid? ChampionshipId,
    MonthSheet? Sheet,
    IReadOnlyList<GuestAccount> Guests,
    IReadOnlyList<Guid> RegularIds,
    IReadOnlyList<OpeningItem> Openings,
    IReadOnlyList<SplitDto> Splits);

/// <param name="EntryId">Lançamento que a diretoria pode apagar. Nulo para jogos.</param>
/// <param name="Balance">Saldo depois desta linha.</param>
public sealed record StatementLine(DateOnly Date, string Description, string? Note, decimal Amount, decimal Balance, Guid? EntryId);

/// <summary>Jogo encerrado em que a pessoa esteve em quadra.</summary>
/// <param name="Score">Gols ou pontos do time dela. Nulo em jogo importado só com o saldo.</param>
/// <param name="Difference">Saldo do time dela: positivo se venceu.</param>
public sealed record PlayedGame(Guid Id, DateOnly Date, string Championship, int? Score, int? Against, int Difference);

/// <param name="Lines">Da mais nova para a mais antiga.</param>
/// <param name="Games">Jogos em qualquer campeonato do clube, com ou sem cobrança, do mais novo para o mais antigo.</param>
public sealed record Statement(PersonDto Person, decimal Balance, IReadOnlyList<StatementLine> Lines, IReadOnlyList<PlayedGame> Games);

public sealed record GameChargeDto(PersonDto Person, bool IsRegular, decimal Price, bool IsCharged, bool IsLate, bool IsManual);

public sealed record GameCharges(Guid GameDayId, DateOnly Date, GameDayStatus Status, IReadOnlyList<GameChargeDto> People);

/// <summary>
/// Controle de pagamentos do clube: mensalistas pagam o mês e têm saldo; avulsos devem os jogos que jogaram; rateios ficam à parte.
/// Cada pessoa tem um saldo só no clube, calculado dos lançamentos e das listas de jogo.
/// </summary>
public sealed class FinanceService(
    ClubAccess access,
    IChampionshipBillingRepository billings,
    ILedgerRepository ledger,
    IExpenseSplitRepository splits,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    IPersonRepository people,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <param name="month">Mês no formato "2026-12". Nulo: o atual.</param>
    public async Task<ClubFinance> GetAsync(Guid clubId, Guid? championshipId, string? month, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var canManage = club.IsBoard(me);
        var today = clock.Today();
        var start = MonthStart(month, today);
        var book = await BookAsync(clubId, ct);
        var clubSplits = await splits.ListByClubAsync(clubId, ct);

        var listed = book.Championships.Where(c => canManage || book.BillingOf(c.Id) is not null).OrderBy(c => c.Name).ToList();
        var selected = championshipId is { } id
            ? listed.FirstOrDefault(c => c.Id == id) ?? throw new NotFoundException("Campeonato não encontrado.")
            : listed.FirstOrDefault(c => book.BillingOf(c.Id) is not null) ?? listed.FirstOrDefault();
        var regularIds = selected is null ? [] : book.RegularsOf(selected, start);

        bool CanSee(Guid personId) => canManage || personId == me;
        var accountIds = book.PersonIds.Where(p => !regularIds.Contains(p) && CanSee(p) && book.BalanceOf(p) != 0).ToList();
        var names = await people.NamesAsync(
            [.. regularIds, .. accountIds, .. clubSplits.SelectMany(s => s.Shares).Select(s => s.PersonId)], images, ct);

        return new ClubFinance(
            canManage,
            book.BalanceOf(me),
            [
                .. listed.Select(c => new BilledChampionship(c.Id, c.Name, book.BillingOf(c.Id) is { } b
                    ? new BillingDto(b.StartsOn, b.NoticeDays, b.PriceOn(today).Regular, b.PriceOn(today).Guest)
                    : null)),
            ],
            selected?.Id,
            selected is not null && book.BillingOf(selected.Id) is { } billing
                ? SheetOf(book, selected, billing, start, today, [.. regularIds.Where(CanSee).Select(p => names[p]).OrderBy(p => p.Name)])
                : null,
            [
                .. accountIds.Select(p =>
                {
                    var debt = OpenDebt.From(book.BalanceOf(p), book.GameDebtsOf(p));
                    return new GuestAccount(names[p], book.BalanceOf(p), debt.Games, debt.Older);
                }).OrderBy(a => a.Balance).ThenBy(a => a.Person.Name),
            ],
            canManage ? [.. book.Championships.SelectMany(c => c.Roster).Where(p => p.Kind == PlayerKind.Regular).Select(p => p.PersonId).Distinct()] : [],
            canManage ? [.. book.Entries.Where(e => e.Kind == LedgerKind.Opening).Select(e => new OpeningItem(e.PersonId, e.Amount, e.Note))] : [],
            [
                .. clubSplits.Where(s => canManage || s.Shares.Any(x => x.PersonId == me)).OrderByDescending(s => s.Date).ThenByDescending(s => s.Id)
                    .Select(s => new SplitDto(
                        s.Id, s.Title, s.Date, s.Total, s.Shares.Count,
                        [.. s.Shares.Where(x => CanSee(x.PersonId)).Select(x => new ShareDto(names[x.PersonId], x.Amount, x.IsPaid)).OrderBy(x => x.Person.Name)])),
            ]);
    }

    /// <summary>Extrato de uma pessoa. O membro só vê o próprio.</summary>
    public async Task<Statement> StatementAsync(Guid clubId, Guid personId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        if (personId != me && !club.IsBoard(me))
        {
            throw new ForbiddenException("Só a diretoria vê a conta dos outros.");
        }

        var book = await BookAsync(clubId, ct);
        if (!club.IsMember(personId) && !book.PersonIds.Contains(personId))
        {
            throw new NotFoundException("Pessoa não encontrada no clube.");
        }

        var names = book.Championships.ToDictionary(c => c.Id, c => c.Name);
        var games = book.Games.ToDictionary(g => g.Id, g => names[g.ChampionshipId]);
        var balance = 0m;
        var lines = book.Entries.Where(e => e.PersonId == personId)
            .Select(e => (e.Date, Order: e.Kind == LedgerKind.Opening ? 0 : 1, Description: LabelOf(e.Kind), e.Note, e.Amount, EntryId: (Guid?)e.Id))
            .Concat(book.ChargesOf(personId).Where(c => c.IsCharged)
                .Select(c => (c.Date, Order: 2, Description: $"Jogo · {games[c.GameDayId]}", Note: c.IsLate ? "Saiu fora do prazo" : null, Amount: -c.Amount, EntryId: (Guid?)null)))
            .OrderBy(l => l.Order == 0 ? 0 : 1).ThenBy(l => l.Date).ThenBy(l => l.Order)
            .Select(l => new StatementLine(l.Date, l.Description, l.Note, l.Amount, balance += l.Amount, l.EntryId))
            .Reverse().ToList();
        // O livro só traz os jogos dos campeonatos com cobrança.
        var unbilled = await gameDays.ListByChampionshipsAsync([.. names.Keys.Where(id => book.BillingOf(id) is null)], ct);
        var played = book.Games.Concat(unbilled).Where(g => g.Status == GameDayStatus.Finished).OrderByDescending(g => g.Date)
            .Select(g => (Game: g, Entry: g.FindByPerson(personId)))
            .Where(x => x.Entry is { IsPlaying: true, Side: not null })
            .Select(x =>
            {
                var side = x.Entry!.Side!.Value;
                var (score, against) = side == Side.A ? (x.Game.ScoreA, x.Game.ScoreB) : (x.Game.ScoreB, x.Game.ScoreA);
                return new PlayedGame(x.Game.Id, x.Game.Date, names[x.Game.ChampionshipId], score, against, x.Game.DifferenceFor(side));
            }).ToList();
        return new Statement((await people.NamesAsync([personId], images, ct))[personId], balance, lines, played);
    }

    public async Task ConfigureAsync(Guid championshipId, BillingRequest request, CancellationToken ct)
    {
        var championship = await championships.GetAsync(championshipId, ct);
        await access.BoardAsync(championship.ClubId, ct);
        if ((await billings.ListByClubAsync(championship.ClubId, ct)).FirstOrDefault(b => b.ChampionshipId == championshipId) is { } billing)
        {
            billing.Configure(request.StartsOn, request.NoticeDays);
            billing.ChangePrice(request.PriceFrom ?? clock.Today(), request.RegularPrice, request.GuestPrice);
        }
        else
        {
            billings.Add(ChampionshipBilling.Create(championship, request.StartsOn, request.NoticeDays, request.RegularPrice, request.GuestPrice));
        }

        await unitOfWork.SaveAsync(ct);
    }

    public async Task<Guid> AddEntryAsync(Guid clubId, LedgerRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        if (request.Kind == LedgerKind.Opening)
        {
            throw new DomainException("Lance o saldo inicial em \"Saldos iniciais\".");
        }

        if (request.Kind == LedgerKind.GuestGame)
        {
            throw new DomainException("Lance os jogos do avulso em \"Adicionar avulso\".");
        }

        var entry = LedgerEntry.Create(club, request.PersonId, request.Kind, request.Amount, request.Date, request.Note);
        ledger.Add(entry);
        await unitOfWork.SaveAsync(ct);
        return entry.Id;
    }

    /// <summary>Anota os jogos que um avulso deve, um lançamento por dia.</summary>
    public async Task AddGuestGamesAsync(Guid clubId, GuestGamesRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var dates = request.Dates.Distinct().Order().ToList();
        if (dates.Count == 0)
        {
            throw new DomainException("Informe pelo menos um dia de jogo.");
        }

        // Sem isto, o mesmo jogo seria cobrado pela lista e à mão.
        var charged = (await BookAsync(clubId, ct)).GameDebtsOf(request.PersonId).Select(g => g.Date).ToHashSet();
        if (dates.Find(charged.Contains) is var repeated && repeated != default)
        {
            throw new DomainException($"O jogo de {repeated:dd/MM/yyyy} já está na conta desta pessoa.");
        }

        foreach (var date in dates)
        {
            ledger.Add(LedgerEntry.Create(club, request.PersonId, LedgerKind.GuestGame, -request.Amount, date, request.Note));
        }

        await unitOfWork.SaveAsync(ct);
    }

    public async Task RemoveEntryAsync(Guid entryId, CancellationToken ct)
    {
        var entry = await ledger.GetAsync(entryId, ct);
        await access.BoardAsync(entry.ClubId, ct);
        ledger.Remove(entry);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task SetOpeningsAsync(Guid clubId, OpeningRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        if (request.Items.DistinctBy(i => i.PersonId).Count() != request.Items.Count)
        {
            throw new DomainException("Há uma pessoa repetida nos saldos iniciais.");
        }

        var current = (await ledger.ListByClubAsync(clubId, ct)).Where(e => e.Kind == LedgerKind.Opening).ToDictionary(e => e.PersonId);
        var wanted = request.Items.Where(i => i.Amount != 0).ToDictionary(i => i.PersonId);
        foreach (var entry in current.Values)
        {
            // O que não mudou fica com a data em que foi lançado, inclusive o de quem já saiu do clube.
            if (wanted.TryGetValue(entry.PersonId, out var same) && same.Amount == entry.Amount && (same.Note ?? "").Trim() == (entry.Note ?? ""))
            {
                wanted.Remove(entry.PersonId);
                continue;
            }

            ledger.Remove(entry);
        }

        foreach (var item in wanted.Values)
        {
            ledger.Add(LedgerEntry.Create(club, item.PersonId, LedgerKind.Opening, item.Amount, request.Date, item.Note));
        }

        await unitOfWork.SaveAsync(ct);
    }

    public async Task<GameCharges> GameAsync(Guid gameDayId, CancellationToken ct)
    {
        var (day, championship, billing) = await LoadGameAsync(gameDayId, ct);
        var charges = billing.ChargesOf(day, championship);
        var names = await people.NamesAsync(charges.Select(c => c.PersonId), images, ct);
        return new GameCharges(day.Id, day.Date, day.Status,
        [
            .. charges.Select(c => new GameChargeDto(names[c.PersonId], c.IsRegular, c.Price, c.IsCharged, c.IsLate, c.IsManual))
                .OrderByDescending(c => c.IsRegular).ThenBy(c => c.Person.Name),
        ]);
    }

    public async Task DecideGameAsync(Guid gameDayId, GameChargesRequest request, CancellationToken ct)
    {
        var (day, championship, billing) = await LoadGameAsync(gameDayId, ct);
        billing.Decide(day, championship, request.Charges.DistinctBy(c => c.PersonId).ToDictionary(c => c.PersonId, c => c.IsCharged));
        await unitOfWork.SaveAsync(ct);
    }

    public async Task<Guid> CreateSplitAsync(Guid clubId, SplitRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var split = ExpenseSplit.Create(club, request.Title, request.Date, request.Total, request.PersonIds);
        splits.Add(split);
        await unitOfWork.SaveAsync(ct);
        return split.Id;
    }

    public Task UpdateSplitAsync(Guid splitId, SplitRequest request, CancellationToken ct) =>
        ManageSplitAsync(splitId, (split, club) => split.Change(club, request.Title, request.Date, request.Total, request.PersonIds), ct);

    public Task SetSharePaidAsync(Guid splitId, Guid personId, bool isPaid, CancellationToken ct) =>
        ManageSplitAsync(splitId, (split, _) => split.SetPaid(personId, isPaid), ct);

    public Task RemoveSplitAsync(Guid splitId, CancellationToken ct) => ManageSplitAsync(splitId, (split, _) => splits.Remove(split), ct);

    private async Task ManageSplitAsync(Guid splitId, Action<ExpenseSplit, Club> change, CancellationToken ct)
    {
        var split = await splits.GetAsync(splitId, ct);
        change(split, (await access.BoardAsync(split.ClubId, ct)).Club);
        await unitOfWork.SaveAsync(ct);
    }

    private async Task<(GameDay Day, Championship Championship, ChampionshipBilling Billing)> LoadGameAsync(Guid gameDayId, CancellationToken ct)
    {
        var day = await gameDays.GetAsync(gameDayId, ct);
        var championship = await championships.GetAsync(day.ChampionshipId, ct);
        await access.BoardAsync(championship.ClubId, ct);
        var billing = (await billings.ListByClubAsync(championship.ClubId, ct)).FirstOrDefault(b => b.ChampionshipId == championship.Id)
            ?? throw new DomainException("A cobrança deste campeonato ainda não foi ligada.");
        return (day, championship, billing);
    }

    private static MonthSheet SheetOf(
        Book book, Championship championship, ChampionshipBilling billing, DateOnly start, DateOnly today, IReadOnlyList<PersonDto> regulars)
    {
        var end = start.AddMonths(1);
        var games = book.Games.Where(g => g.ChampionshipId == championship.Id && g.Date >= start && g.Date < end && g.Date >= billing.StartsOn)
            .OrderBy(g => g.Date).ToList();
        var upcoming = UpcomingDates(championship, billing, games, start, end, today);
        var upcomingCost = upcoming.Sum(d => billing.PriceOn(d).Regular);

        return new MonthSheet(
            start.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            [.. games.Select(g => new SheetGame(g.Id, g.Date, g.Status))],
            upcoming.Count,
            [
                .. regulars.Select(person =>
                {
                    var entries = book.Entries.Where(e => e.PersonId == person.Id).ToList();
                    var charges = book.ChargesOf(person.Id).ToList();
                    // O saldo inicial não é dinheiro que entrou no mês, então conta como o que veio de antes.
                    var opening = entries.Where(e => e.Date < start || (e.Kind == LedgerKind.Opening && e.Date < end)).Sum(e => e.Amount)
                        - charges.Where(c => c.Date < start).Sum(c => c.Amount);
                    decimal InMonth(LedgerKind kind) => entries.Where(e => e.Kind == kind && e.Date >= start && e.Date < end).Sum(e => e.Amount);
                    var (paid, adjustments) = (InMonth(LedgerKind.Payment), InMonth(LedgerKind.Adjustment) + InMonth(LedgerKind.GuestGame));
                    var month = charges.Where(c => c.Date >= start && c.Date < end).ToList();
                    var here = month.Where(c => games.Exists(g => g.Id == c.GameDayId)).ToList();
                    var closing = opening + paid + adjustments - month.Sum(c => c.Amount);
                    var isRegular = championship.FindPlayer(person.Id)?.Kind == PlayerKind.Regular;
                    return new SheetRow(
                        person, opening, paid, adjustments, month.Sum(c => c.Amount) - here.Sum(c => c.Amount),
                        [.. here.Select(c => new SheetCharge(c.GameDayId, c.Amount, c.IsLate, c.IsManual))],
                        closing, Math.Max(0, (isRegular ? upcomingCost : 0) - closing));
                }),
            ]);
    }

    /// <summary>
    /// Dias de jogo que ainda vêm no mês: os marcados e, nas semanas sem jogo marcado, o dia de sempre dentro da temporada.
    /// Jogo cancelado ou que mudou de dia ocupa a semana dele.
    /// </summary>
    private static List<DateOnly> UpcomingDates(
        Championship championship, ChampionshipBilling billing, IReadOnlyList<GameDay> games, DateOnly start, DateOnly end, DateOnly today)
    {
        var dates = games.Where(g => g.Status is not (GameDayStatus.Finished or GameDayStatus.Cancelled)).Select(g => g.Date).ToList();
        for (var date = start; date < end; date = date.AddDays(1))
        {
            if (date.DayOfWeek == championship.MatchDay && date >= today && date >= billing.StartsOn
                && championship.Seasons.Any(s => s.Contains(date)) && !games.Any(g => Math.Abs(g.Date.DayNumber - date.DayNumber) <= 3))
            {
                dates.Add(date);
            }
        }

        return dates;
    }

    private static DateOnly MonthStart(string? month, DateOnly today)
    {
        if (month is null)
        {
            return new DateOnly(today.Year, today.Month, 1);
        }

        return DateOnly.TryParseExact($"{month}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) && start.Year is >= 2000 and <= 2100
            ? start
            : throw new DomainException("Mês inválido.");
    }

    private static string LabelOf(LedgerKind kind) => kind switch
    {
        LedgerKind.Opening => "Saldo inicial",
        LedgerKind.Payment => "Pagamento",
        LedgerKind.GuestGame => "Jogo como avulso",
        _ => "Acerto",
    };

    private async Task<Book> BookAsync(Guid clubId, CancellationToken ct)
    {
        var clubChampionships = await championships.ListByClubsAsync([clubId], ct);
        var clubBillings = (await billings.ListByClubAsync(clubId, ct)).ToDictionary(b => b.ChampionshipId);
        var games = await gameDays.ListByChampionshipsAsync([.. clubBillings.Keys], ct);
        var byId = clubChampionships.ToDictionary(c => c.Id);
        var charges = games.SelectMany(g => clubBillings[g.ChampionshipId].ChargesOf(g, byId[g.ChampionshipId])).ToLookup(c => c.PersonId);
        return new Book(clubChampionships, clubBillings, games, await ledger.ListByClubAsync(clubId, ct), charges);
    }

    /// <summary>Todas as contas do clube.</summary>
    private sealed record Book(
        IReadOnlyList<Championship> Championships,
        IReadOnlyDictionary<Guid, ChampionshipBilling> Billings,
        IReadOnlyList<GameDay> Games,
        IReadOnlyList<LedgerEntry> Entries,
        ILookup<Guid, GameCharge> Charges)
    {
        public IEnumerable<Guid> PersonIds => Entries.Select(e => e.PersonId).Union(Charges.Select(c => c.Key));

        public ChampionshipBilling? BillingOf(Guid championshipId) => Billings.GetValueOrDefault(championshipId);

        public IEnumerable<GameCharge> ChargesOf(Guid personId) => Charges[personId];

        /// <summary>Jogos que a pessoa paga: os das listas e os anotados à mão.</summary>
        public IEnumerable<(DateOnly Date, decimal Amount)> GameDebtsOf(Guid personId) => Charges[personId].Where(c => c.IsCharged).Select(c => (c.Date, c.Amount))
            .Concat(Entries.Where(e => e.PersonId == personId && e.Kind == LedgerKind.GuestGame).Select(e => (e.Date, -e.Amount)));

        public decimal BalanceOf(Guid personId) => Entries.Where(e => e.PersonId == personId).Sum(e => e.Amount) - Charges[personId].Sum(c => c.Amount);

        /// <summary>Mensalistas de hoje e quem foi cobrado como mensalista no mês.</summary>
        public HashSet<Guid> RegularsOf(Championship championship, DateOnly month)
        {
            var games = Games.Where(g => g.ChampionshipId == championship.Id && g.Date >= month && g.Date < month.AddMonths(1)).Select(g => g.Id).ToHashSet();
            return
            [
                .. championship.Roster.Where(p => p.Kind == PlayerKind.Regular).Select(p => p.PersonId),
                .. Charges.SelectMany(c => c).Where(c => c is { IsRegular: true, IsCharged: true } && games.Contains(c.GameDayId)).Select(c => c.PersonId),
            ];
        }
    }
}
