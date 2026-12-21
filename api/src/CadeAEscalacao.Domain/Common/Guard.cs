namespace CadeAEscalacao.Domain.Common;

/// <summary>Verificações repetidas nas entidades.</summary>
internal static class Guard
{
    public static string Text(string? value, string field, int maxLength = 80)
    {
        var text = value?.Trim() ?? "";
        Ensure(text.Length > 0, $"{field}: preenchimento obrigatório.");
        Ensure(text.Length <= maxLength, $"{field}: use no máximo {maxLength} caracteres.");
        return text;
    }

    public static void Ensure(bool condition, string message)
    {
        if (!condition)
        {
            throw new DomainException(message);
        }
    }

    public static void Period(DateOnly startsOn, DateOnly endsOn) =>
        Ensure(endsOn >= startsOn, "A data de fim não pode ser antes da data de início.");

    public static void InRange(int value, int min, int max, string field) =>
        Ensure(value >= min && value <= max, $"{field}: use um valor de {min} a {max}.");
}
