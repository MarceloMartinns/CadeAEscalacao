using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Domain.Finance;

/// <summary>Quanto custa um jogo a partir de uma data. Os jogos anteriores continuam com o valor da época.</summary>
public sealed class GamePrice
{
    internal GamePrice(DateOnly from, decimal regular, decimal guest)
    {
        From = from;
        Regular = regular;
        Guest = guest;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public DateOnly From { get; private init; }

    /// <summary>Valor do mensalista.</summary>
    public decimal Regular { get; private init; }

    /// <summary>Valor do avulso: os suplentes, fixos ou esporádicos.</summary>
    public decimal Guest { get; private init; }
}

/// <summary>Decisão da diretoria que vale no lugar da regra, para uma pessoa num jogo.</summary>
public sealed class ChargeOverride
{
    internal ChargeOverride(Guid gameDayId, Guid personId, bool isCharged)
    {
        GameDayId = gameDayId;
        PersonId = personId;
        IsCharged = isCharged;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid GameDayId { get; private init; }

    public Guid PersonId { get; internal set; }

    public bool IsCharged { get; private init; }
}

/// <summary>A cobrança de uma pessoa num jogo, já com a decisão da diretoria.</summary>
/// <param name="IsRegular">Cobrada como mensalista. Falso: como avulso.</param>
/// <param name="IsLate">Saiu da lista depois do prazo.</param>
/// <param name="IsManual">A diretoria decidiu diferente da regra.</param>
public sealed record GameCharge(Guid GameDayId, DateOnly Date, Guid PersonId, bool IsRegular, decimal Price, bool IsCharged, bool IsLate, bool IsManual)
{
    public decimal Amount => IsCharged ? Price : 0;
}

/// <summary>
/// Cobrança dos jogos de um campeonato individual. As cobranças não são gravadas: saem sempre das listas de jogo,
/// dos valores da época e das decisões da diretoria, então corrigir um jogo corrige a conta.
/// </summary>
public sealed class ChampionshipBilling : AggregateRoot
{
    private readonly List<GamePrice> _prices = [];
    private readonly List<ChargeOverride> _overrides = [];

    private ChampionshipBilling(Guid clubId, Guid championshipId)
    {
        ClubId = clubId;
        ChampionshipId = championshipId;
    }

    public Guid ClubId { get; private init; }

    public Guid ChampionshipId { get; private init; }

    /// <summary>Primeiro dia cobrado. O que veio antes entra pelo saldo inicial.</summary>
    public DateOnly StartsOn { get; private set; }

    /// <summary>Com quantos dias de antecedência o mensalista pode sair da lista sem pagar.</summary>
    public int NoticeDays { get; private set; }

    public IReadOnlyList<GamePrice> Prices => _prices;

    public IReadOnlyList<ChargeOverride> Overrides => _overrides;

    public static ChampionshipBilling Create(Championship championship, DateOnly startsOn, int noticeDays, decimal regular, decimal guest)
    {
        var billing = new ChampionshipBilling(championship.ClubId, championship.Id);
        billing.Configure(startsOn, noticeDays);
        billing.ChangePrice(startsOn, regular, guest);
        return billing;
    }

    public void Configure(DateOnly startsOn, int noticeDays)
    {
        Guard.InRange(noticeDays, 0, 30, "Dias de antecedência");
        (StartsOn, NoticeDays) = (startsOn, noticeDays);
    }

    /// <summary>Muda os valores dos jogos a partir de uma data. Repetir os mesmos valores não muda nada.</summary>
    public void ChangePrice(DateOnly from, decimal regular, decimal guest)
    {
        Money.EnsurePrice(regular, "Valor do mensalista");
        Money.EnsurePrice(guest, "Valor do avulso");
        if (_prices.Count > 0 && _prices.Where(p => p.From >= from).Append(PriceOn(from)).All(p => p.Regular == regular && p.Guest == guest))
        {
            return;
        }

        _prices.RemoveAll(p => p.From >= from);
        _prices.Add(new GamePrice(from, regular, guest));
    }

    /// <summary>Valor em vigor no dia. Antes do primeiro valor, vale o primeiro.</summary>
    public GamePrice PriceOn(DateOnly date) =>
        _prices.Where(p => p.From <= date).MaxBy(p => p.From) ?? _prices.MinBy(p => p.From)!;

    /// <summary>
    /// Cobranças de um jogo encerrado: quem jogou paga, e o mensalista que saiu fora do prazo também.
    /// Jogo cancelado não é cobrado, a não ser que a diretoria decida.
    /// </summary>
    public IReadOnlyList<GameCharge> ChargesOf(GameDay day, Championship championship)
    {
        if (day.Date < StartsOn || day.Status is not (GameDayStatus.Finished or GameDayStatus.Cancelled))
        {
            return [];
        }

        var price = PriceOn(day.Date);
        var decisions = _overrides.Where(o => o.GameDayId == day.Id).ToDictionary(o => o.PersonId, o => o.IsCharged);
        var regulars = championship.Roster.Where(p => p.Kind == PlayerKind.Regular).Select(p => p.PersonId);
        return
        [
            .. day.Entries.Select(e => e.PersonId).OfType<Guid>().Union(regulars).Union(decisions.Keys).Select(personId =>
            {
                var entry = day.FindByPerson(personId);
                var isRegular = (entry?.Kind ?? championship.FindPlayer(personId)?.Kind) == PlayerKind.Regular;
                var isLate = isRegular && entry is { IsOut: true, LeftOn: { } leftOn } && leftOn > day.Date.AddDays(-NoticeDays);
                var byRule = day.Status == GameDayStatus.Finished && (entry is { IsPlaying: true } || isLate);
                var isCharged = decisions.GetValueOrDefault(personId, byRule);
                return new GameCharge(
                    day.Id, day.Date, personId, isRegular, isRegular ? price.Regular : price.Guest, isCharged, isLate, isCharged != byRule);
            }),
        ];
    }

    /// <summary>Decide quem paga o jogo. Só fica guardado o que for diferente da regra; vazio volta tudo ao automático.</summary>
    public void Decide(GameDay day, Championship championship, IReadOnlyDictionary<Guid, bool> decisions)
    {
        Guard.Ensure(day.Date >= StartsOn, "Este jogo é de antes do início da cobrança.");
        Guard.Ensure(day.Status is GameDayStatus.Finished or GameDayStatus.Cancelled, "A cobrança só pode ser mudada depois do jogo.");
        // Quem já saiu do elenco, mas tinha uma decisão neste jogo, continua valendo.
        var known = ChargesOf(day, championship).Select(c => c.PersonId).ToHashSet();
        _overrides.RemoveAll(o => o.GameDayId == day.Id);
        var byRule = ChargesOf(day, championship).ToDictionary(c => c.PersonId, c => c.IsCharged);
        foreach (var (personId, isCharged) in decisions)
        {
            Guard.Ensure(known.Contains(personId) || championship.FindPlayer(personId) is not null, "Esta pessoa não está no campeonato.");
            if (isCharged != byRule.GetValueOrDefault(personId))
            {
                _overrides.Add(new ChargeOverride(day.Id, personId, isCharged));
            }
        }
    }

    public void ReplacePerson(Guid fromId, Guid toId)
    {
        foreach (var item in _overrides.Where(o => o.PersonId == fromId))
        {
            item.PersonId = toId;
        }
    }
}
