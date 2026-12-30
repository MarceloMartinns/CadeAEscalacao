using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Finance;

internal static class Money
{
    private const decimal Max = 100_000;

    /// <summary>Preço ou total: nunca negativo e com centavos inteiros.</summary>
    public static void EnsurePrice(decimal value, string field) =>
        Guard.Ensure(value is >= 0 and <= Max && decimal.Round(value, 2) == value, $"{field}: use um valor de 0 a 100.000, com até duas casas.");

    public static void EnsureAmount(decimal value, string field) =>
        Guard.Ensure(Math.Abs(value) <= Max && decimal.Round(value, 2) == value, $"{field}: use um valor de até 100.000, com até duas casas.");
}

public enum LedgerKind
{
    /// <summary>Saldo que a pessoa já tinha (ou devia) quando o controle começou. Um por pessoa.</summary>
    Opening,

    Payment,

    /// <summary>Acerto a favor ou contra, com o motivo na anotação.</summary>
    Adjustment,

    /// <summary>Jogo que um avulso deve, anotado à mão pela diretoria. A data é a do jogo.</summary>
    GuestGame,
}

/// <summary>Dinheiro lançado pela diretoria na conta de uma pessoa no clube. Os jogos são descontados à parte.</summary>
public sealed class LedgerEntry : AggregateRoot
{
    private LedgerEntry(Guid clubId, Guid personId, LedgerKind kind, decimal amount, DateOnly date, string? note)
    {
        ClubId = clubId;
        PersonId = personId;
        Kind = kind;
        Amount = amount;
        Date = date;
        Note = note;
    }

    public Guid ClubId { get; private init; }

    public Guid PersonId { get; private set; }

    public LedgerKind Kind { get; private init; }

    /// <summary>Positivo a favor da pessoa; negativo, ela deve.</summary>
    public decimal Amount { get; private init; }

    public DateOnly Date { get; private init; }

    public string? Note { get; private set; }

    public static LedgerEntry Create(Club club, Guid personId, LedgerKind kind, decimal amount, DateOnly date, string? note)
    {
        Guard.Ensure(club.IsMember(personId), "Esta pessoa não é do clube.");
        Money.EnsureAmount(amount, "Valor");
        Guard.Ensure(amount != 0, "Informe um valor diferente de zero.");
        Guard.Ensure(kind != LedgerKind.Payment || amount > 0, "O pagamento precisa ser maior que zero.");
        Guard.Ensure(kind != LedgerKind.GuestGame || amount < 0, "O jogo do avulso precisa ser uma dívida.");
        Guard.Ensure(kind != LedgerKind.Adjustment || !string.IsNullOrWhiteSpace(note), "Escreva o motivo do acerto.");
        return new LedgerEntry(club.Id, personId, kind, amount, date, string.IsNullOrWhiteSpace(note) ? null : Guard.Text(note, "Anotação", 200));
    }

    public void ReplacePerson(Guid toId) => PersonId = toId;

    /// <summary>Apaga a anotação, que pode citar quem excluiu a conta. O valor fica, para o caixa do clube continuar certo.</summary>
    public void EraseNote() => Note = null;
}

/// <summary>O que falta pagar de uma dívida: os jogos em aberto e o que vem de antes deles.</summary>
/// <param name="Games">Dias dos jogos em aberto, do mais antigo para o mais novo.</param>
/// <param name="Older">Parte da dívida que não é de jogos cobrados aqui, como a do saldo inicial.</param>
public sealed record OpenDebt(IReadOnlyList<DateOnly> Games, decimal Older)
{
    /// <summary>O pagamento cobre primeiro o mais antigo, então a dívida fica nos jogos mais novos.</summary>
    public static OpenDebt From(decimal balance, IEnumerable<(DateOnly Date, decimal Amount)> charges)
    {
        var debt = Math.Max(0, -balance);
        var games = new List<DateOnly>();
        foreach (var charge in charges.Where(c => c.Amount > 0).OrderByDescending(c => c.Date))
        {
            if (debt <= 0)
            {
                break;
            }

            games.Insert(0, charge.Date);
            debt -= charge.Amount;
        }

        return new OpenDebt(games, Math.Max(0, debt));
    }
}
