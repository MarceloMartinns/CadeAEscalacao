using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Bets;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Application.Bets;

/// <param name="Pick">No amistoso, <c>Win</c>, <c>Draw</c> ou <c>Loss</c> do clube; na temporada, o id de quem termina em 1º.</param>
public sealed record WagerRequest(string Pick, int Amount);

public enum BetMarketKind
{
    Friendly,
    Season,
}

public enum BetMarketStatus
{
    Open,

    /// <summary>Fechada, esperando o resultado.</summary>
    Closed,

    Settled,

    /// <summary>Cancelada ou sem resultado: os pontos voltaram.</summary>
    Refunded,
}

/// <param name="Key">O que vai em <see cref="WagerRequest.Pick"/>.</param>
/// <param name="Stake">Pontos apostados nesta opção, por todos.</param>
public sealed record BetOption(string Key, string Label, int Stake, int Bettors);

/// <param name="Payout">Quanto recebi. Nulo enquanto não há resultado.</param>
public sealed record MyWager(string Pick, int Amount, int? Payout);

/// <param name="Id">Id do amistoso ou da temporada.</param>
/// <param name="ClosesAt">Hora do amistoso. Na temporada, as apostas fecham no primeiro jogo encerrado.</param>
/// <param name="WinningKeys">Opções que ganharam, depois do resultado.</param>
public sealed record BetMarket(
    BetMarketKind Kind,
    Guid Id,
    string Title,
    string Subtitle,
    DateTimeOffset? ClosesAt,
    BetMarketStatus Status,
    int Pool,
    IReadOnlyList<BetOption> Options,
    MyWager? Mine,
    IReadOnlyList<string> WinningKeys);

/// <param name="Balance">Pontos de agora, com as apostas abertas descontadas.</param>
public sealed record Bettor(PersonDto Person, int Balance, int Hits);

/// <param name="Available">Meus pontos livres para apostar.</param>
/// <param name="Bettors">Membros do clube, do maior saldo para o menor.</param>
public sealed record ClubBets(int Available, IReadOnlyList<BetMarket> Markets, IReadOnlyList<Bettor> Bettors);

/// <summary>
/// Apostas do clube em pontos fictícios: no resultado dos amistosos marcados e em quem termina cada temporada em 1º.
/// Nada é pago na hora do resultado: o saldo é sempre calculado a partir das apostas e dos resultados.
/// </summary>
public sealed class BetService(
    ClubAccess access,
    IClubRepository clubs,
    IWagerRepository wagers,
    IFriendlyRepository friendlies,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    IPersonRepository people,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<ClubBets> ListAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ClubSection.Bets, ct);
        var book = await BookAsync(club, ct);
        var markets = book.Markets.Where(m => m.Status is BetMarketStatus.Open || m.Wagers.Count > 0).ToList();
        var names = await people.NamesAsync(
            [.. club.Members.Select(m => m.PersonId), .. markets.SelectMany(m => m.Options).Select(o => o.PersonId).OfType<Guid>()], images, ct);

        return new ClubBets(
            book.Balance(me),
            [
                .. markets.OrderBy(m => (int)m.Status).ThenBy(m => m.Status == BetMarketStatus.Open ? m.Sort.Ticks : -m.Sort.Ticks).Select(m =>
                {
                    var mine = m.Wagers.FirstOrDefault(w => w.PersonId == me);
                    return new BetMarket(
                        m.Kind, m.Id, m.Title, m.Subtitle, m.ClosesAt, m.Status, m.Wagers.Sum(w => w.Amount),
                        [
                            .. m.Options.Select(o =>
                            {
                                var on = m.Wagers.Where(w => KeyOf(w) == o.Key).ToList();
                                return new BetOption(o.Key, o.PersonId is { } id ? names[id].Name : o.Label, on.Sum(w => w.Amount), on.Count);
                            }),
                        ],
                        mine is null ? null : new MyWager(KeyOf(mine), mine.Amount, m.Payouts?[mine.Id]),
                        m.WinningKeys);
                }),
            ],
            [
                .. club.Members.Select(member => new Bettor(names[member.PersonId], book.Balance(member.PersonId), book.Hits(member.PersonId)))
                    .OrderByDescending(b => b.Balance).ThenBy(b => b.Person.Name),
            ]);
    }

    public async Task BetOnFriendlyAsync(Guid clubId, Guid friendlyId, WagerRequest request, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ClubSection.Bets, ct);
        var friendly = await friendlies.GetAsync(friendlyId, ct);
        if (friendly.ClubId != clubId && friendly.OpponentClubId != clubId)
        {
            throw new NotFoundException("Amistoso não encontrado.");
        }

        var outcome = Enum.TryParse<GameOutcome>(request.Pick, out var parsed) && Enum.IsDefined(parsed)
            ? parsed : throw new DomainException("Escolha vitória, empate ou derrota.");
        var book = await BookAsync(club, ct);
        var existing = book.Wagers.FirstOrDefault(w => w.FriendlyId == friendlyId && w.PersonId == me);
        var available = book.Balance(me) + (existing?.Amount ?? 0);
        if (existing is null)
        {
            wagers.Add(Wager.OnFriendly(club, friendly, me, outcome, request.Amount, available, clock.GetUtcNow()));
        }
        else
        {
            existing.ChangeFriendly(club, friendly, outcome, request.Amount, available, clock.GetUtcNow());
        }

        await unitOfWork.SaveAsync(ct);
    }

    public async Task BetOnSeasonAsync(Guid clubId, Guid seasonId, WagerRequest request, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ClubSection.Bets, ct);
        var (championship, season) = await SeasonAsync(clubId, seasonId, ct);
        var picked = Guid.TryParse(request.Pick, out var id) ? id : throw new DomainException("Escolha um membro do clube.");
        var isOpen = BetRules.IsOpen(season, await gameDays.ListByChampionshipsAsync([championship.Id], ct), clock.Today());
        var book = await BookAsync(club, ct);
        var existing = book.Wagers.FirstOrDefault(w => w.SeasonId == seasonId && w.PersonId == me);
        var available = book.Balance(me) + (existing?.Amount ?? 0);
        if (existing is null)
        {
            wagers.Add(Wager.OnSeason(club, championship, season, me, picked, request.Amount, available, isOpen));
        }
        else
        {
            existing.ChangeSeason(club, picked, request.Amount, available, isOpen);
        }

        await unitOfWork.SaveAsync(ct);
    }

    public async Task CancelFriendlyBetAsync(Guid clubId, Guid friendlyId, CancellationToken ct)
    {
        var (_, me) = await access.MemberAsync(clubId, ClubSection.Bets, ct);
        var friendly = await friendlies.GetAsync(friendlyId, ct);
        Guard(BetRules.IsOpen(friendly, clock.GetUtcNow()), "As apostas deste amistoso estão fechadas.");
        await RemoveAsync(clubId, me, w => w.FriendlyId == friendlyId, ct);
    }

    public async Task CancelSeasonBetAsync(Guid clubId, Guid seasonId, CancellationToken ct)
    {
        var (_, me) = await access.MemberAsync(clubId, ClubSection.Bets, ct);
        var (championship, season) = await SeasonAsync(clubId, seasonId, ct);
        Guard(BetRules.IsOpen(season, await gameDays.ListByChampionshipsAsync([championship.Id], ct), clock.Today()), "As apostas desta temporada estão fechadas.");
        await RemoveAsync(clubId, me, w => w.SeasonId == seasonId, ct);
    }

    private static void Guard(bool condition, string message)
    {
        if (!condition)
        {
            throw new DomainException(message);
        }
    }

    private async Task RemoveAsync(Guid clubId, Guid me, Func<Wager, bool> market, CancellationToken ct)
    {
        if ((await wagers.ListByClubAsync(clubId, ct)).FirstOrDefault(w => w.PersonId == me && market(w)) is { } wager)
        {
            wagers.Remove(wager);
            await unitOfWork.SaveAsync(ct);
        }
    }

    private async Task<(Championship Championship, Season Season)> SeasonAsync(Guid clubId, Guid seasonId, CancellationToken ct)
    {
        foreach (var championship in await championships.ListByClubsAsync([clubId], ct))
        {
            if (championship.Seasons.FirstOrDefault(s => s.Id == seasonId) is { } season)
            {
                return (championship, season);
            }
        }

        throw new NotFoundException("Temporada não encontrada.");
    }

    /// <summary>Todas as disputas do clube, com as apostas e, quando já há resultado, quanto cada aposta recebe.</summary>
    private async Task<Book> BookAsync(Club club, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = clock.Today();
        var all = await wagers.ListByClubAsync(club.Id, ct);
        var markets = new List<Market>();

        var clubFriendlies = await friendlies.ListByClubsAsync([club.Id], ct);
        var opponents = (await clubs.ListAsync([.. clubFriendlies.Select(f => f.ClubId == club.Id ? f.OpponentClubId : f.ClubId).OfType<Guid>().Distinct()], ct))
            .ToDictionary(c => c.Id);
        foreach (var friendly in clubFriendlies.Where(f => f.Status is not FriendlyStatus.Proposed))
        {
            var on = all.Where(w => w.FriendlyId == friendly.Id).ToList();
            var outcome = BetRules.OutcomeFor(friendly, club.Id);
            var status = BetRules.IsOpen(friendly, now) ? BetMarketStatus.Open
                : outcome is not null ? BetMarketStatus.Settled
                : friendly.Status is FriendlyStatus.Cancelled or FriendlyStatus.Declined ? BetMarketStatus.Refunded
                : BetMarketStatus.Closed;
            var opponentId = friendly.ClubId == club.Id ? friendly.OpponentClubId : friendly.ClubId;
            var opponent = opponentId is { } id ? opponents[id].Name : friendly.OpponentName!;
            List<MarketOption> options =
            [
                new(nameof(GameOutcome.Win), $"Vitória do {club.Nickname}", null),
                .. ModalityRules.For(friendly.Modality).AllowsDraw ? [new MarketOption(nameof(GameOutcome.Draw), "Empate", null)] : Array.Empty<MarketOption>(),
                new(nameof(GameOutcome.Loss), $"Vitória do {opponent}", null),
            ];
            markets.Add(new Market(
                BetMarketKind.Friendly, friendly.Id, $"Amistoso contra {opponent}", friendly.PlaysAt.ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy HH:mm"),
                friendly.PlaysAt, status, options, on, friendly.PlaysAt.UtcDateTime,
                status == BetMarketStatus.Settled ? [outcome.ToString()!] : [],
                status switch
                {
                    BetMarketStatus.Settled => BetRules.Payouts(on, w => w.Outcome == outcome),
                    BetMarketStatus.Refunded => BetRules.Payouts(on, _ => false),
                    _ => null,
                }));
        }

        var clubChampionships = await championships.ListByClubsAsync([club.Id], ct);
        var days = (await gameDays.ListByChampionshipsAsync([.. clubChampionships.Select(c => c.Id)], ct)).ToLookup(d => d.ChampionshipId);
        foreach (var championship in clubChampionships)
        {
            foreach (var season in championship.Seasons)
            {
                var on = all.Where(w => w.SeasonId == season.Id).ToList();
                var finished = days[championship.Id].Where(d => d.Status == GameDayStatus.Finished && season.Contains(d.Date)).ToList();
                var ended = today > season.EndsOn;
                var winners = ended && finished.Count > 0
                    ? IndividualRanking.Calculate(championship.Scoring, championship.RankingFor(season, today), finished)
                        .Where(l => l.Place == 1).Select(l => l.PersonId).ToHashSet()
                    : [];
                var status = BetRules.IsOpen(season, days[championship.Id], today) ? BetMarketStatus.Open
                    : winners.Count > 0 ? BetMarketStatus.Settled
                    : ended ? BetMarketStatus.Refunded
                    : BetMarketStatus.Closed;
                var picked = on.Select(w => w.PickedPersonId!.Value);
                List<MarketOption> options = [.. club.Members.Select(m => m.PersonId).Union(picked).Select(p => new MarketOption(p.ToString(), "", p))];
                markets.Add(new Market(
                    BetMarketKind.Season, season.Id, $"Quem termina em 1º: {championship.Name}",
                    $"{season.Name} · {season.StartsOn:dd/MM/yyyy} a {season.EndsOn:dd/MM/yyyy}", null, status, options, on,
                    season.StartsOn.ToDateTime(TimeOnly.MinValue),
                    [.. winners.Select(w => w.ToString())],
                    status switch
                    {
                        BetMarketStatus.Settled => BetRules.Payouts(on, w => winners.Contains(w.PickedPersonId!.Value)),
                        BetMarketStatus.Refunded => BetRules.Payouts(on, _ => false),
                        _ => null,
                    }));
            }
        }

        // Apostas de amistosos que deixaram de ser do clube não contam.
        return new Book(markets, [.. markets.SelectMany(m => m.Wagers)]);
    }

    private static string KeyOf(Wager wager) => wager.Outcome?.ToString() ?? wager.PickedPersonId!.Value.ToString();

    private sealed record MarketOption(string Key, string Label, Guid? PersonId);

    private sealed record Market(
        BetMarketKind Kind,
        Guid Id,
        string Title,
        string Subtitle,
        DateTimeOffset? ClosesAt,
        BetMarketStatus Status,
        IReadOnlyList<MarketOption> Options,
        IReadOnlyList<Wager> Wagers,
        DateTime Sort,
        IReadOnlyList<string> WinningKeys,
        IReadOnlyDictionary<Guid, int>? Payouts);

    private sealed record Book(IReadOnlyList<Market> Markets, IReadOnlyList<Wager> Wagers)
    {
        /// <summary>Saldo inicial, mais o que ganhou ou perdeu, menos o que está apostado sem resultado.</summary>
        public int Balance(Guid personId) => BetRules.InitialBalance + Markets.Sum(m =>
            m.Wagers.Where(w => w.PersonId == personId).Sum(w => m.Payouts is null ? -w.Amount : m.Payouts[w.Id] - w.Amount));

        public int Hits(Guid personId) => Markets.Count(m =>
            m.Status == BetMarketStatus.Settled && m.Wagers.Any(w => w.PersonId == personId && m.WinningKeys.Contains(KeyOf(w))));
    }
}
