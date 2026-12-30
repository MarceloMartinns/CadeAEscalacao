namespace CadeAEscalacao.Application.Common;

internal static class ClockExtensions
{
    /// <summary>Horário de Brasília, sem horário de verão desde 2019.</summary>
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    /// <summary>A data de hoje no Brasil. Em UTC, o dia viraria às 21h.</summary>
    public static DateOnly Today(this TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().InBrasilia().DateTime);

    public static DateTimeOffset InBrasilia(this DateTimeOffset time) => time.ToOffset(Brasilia);
}
