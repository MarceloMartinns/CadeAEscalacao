using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Finance;

/// <summary>Parte de uma pessoa num rateio.</summary>
public sealed class SplitShare
{
    internal SplitShare(Guid personId, decimal amount)
    {
        PersonId = personId;
        Amount = amount;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid PersonId { get; internal set; }

    public decimal Amount { get; internal set; }

    public bool IsPaid { get; internal set; }
}

/// <summary>Despesa dividida por igual, como a de um churrasco. Fica separada do saldo dos jogos.</summary>
public sealed class ExpenseSplit : AggregateRoot
{
    private readonly List<SplitShare> _shares = [];

    private ExpenseSplit(Guid clubId)
    {
        ClubId = clubId;
    }

    public Guid ClubId { get; private init; }

    public string Title { get; private set; } = "";

    public DateOnly Date { get; private set; }

    public decimal Total { get; private set; }

    public IReadOnlyList<SplitShare> Shares => _shares;

    public static ExpenseSplit Create(Club club, string title, DateOnly date, decimal total, IReadOnlyCollection<Guid> personIds)
    {
        var split = new ExpenseSplit(club.Id);
        split.Change(club, title, date, total, personIds);
        return split;
    }

    /// <summary>Refaz a divisão. Quem já tinha pago continua como pago.</summary>
    public void Change(Club club, string title, DateOnly date, decimal total, IReadOnlyCollection<Guid> personIds)
    {
        Money.EnsurePrice(total, "Valor total");
        var ids = personIds.Distinct().ToList();
        Guard.Ensure(ids.Count > 0, "Escolha quem participa do rateio.");
        Guard.Ensure(total * 100 >= ids.Count, "O valor total é pequeno demais para dividir.");
        Guard.Ensure(ids.All(id => club.IsMember(id) || _shares.Exists(s => s.PersonId == id)), "O rateio é entre pessoas do clube.");
        (Title, Date, Total) = (Guard.Text(title, "Rateio"), date, total);

        _shares.RemoveAll(s => !ids.Contains(s.PersonId));
        _shares.AddRange(ids.Where(id => !_shares.Exists(s => s.PersonId == id)).ToList().Select(id => new SplitShare(id, 0)));

        // Os centavos que sobram vão um para cada, para a soma bater com o total.
        var cents = (int)(total * 100);
        for (var i = 0; i < _shares.Count; i++)
        {
            _shares[i].Amount = (cents / _shares.Count + (i < cents % _shares.Count ? 1 : 0)) / 100m;
        }
    }

    public void SetPaid(Guid personId, bool isPaid) =>
        (_shares.Find(s => s.PersonId == personId) ?? throw new DomainException("Esta pessoa não está no rateio.")).IsPaid = isPaid;

    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (_shares.Find(s => s.PersonId == fromId) is not { } share)
        {
            return;
        }

        Guard.Ensure(!_shares.Exists(s => s.PersonId == toId), $"As duas pessoas estão no rateio \"{Title}\".");
        share.PersonId = toId;
    }
}
