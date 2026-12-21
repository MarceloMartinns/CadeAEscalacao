namespace CadeAEscalacao.Domain.Common;

public enum Outcome
{
    Win,
    Draw,
    Loss,
}

/// <summary>
/// Pontos por resultado. <see cref="TieBreakWin"/> e <see cref="TieBreakLoss"/> valem no vôlei,
/// quando o jogo só é decidido no último set (3x2 ou 2x1).
/// </summary>
public sealed record ScoringRule(int Win, int Draw, int Loss, int? TieBreakWin = null, int? TieBreakLoss = null)
{
    /// <summary>Padrão do campeonato individual: 3 por vitória, 1 por empate, 0 por derrota.</summary>
    public static ScoringRule Default => new(3, 1, 0);

    public void EnsureValid()
    {
        foreach (var points in new[] { Win, Draw, Loss, TieBreakWin ?? 0, TieBreakLoss ?? 0 })
        {
            Guard.InRange(points, 0, 100, "Pontuação");
        }

        Guard.Ensure(Win > Loss && Win >= Draw, "A vitória precisa valer mais que a derrota e não menos que o empate.");
    }

    /// <summary>Pontos de quem fez saldo <paramref name="difference"/> (positivo: venceu).</summary>
    public int PointsFor(int difference) => difference switch
    {
        1 => TieBreakWin ?? Win,
        -1 => TieBreakLoss ?? Loss,
        > 0 => Win,
        0 => Draw,
        _ => Loss,
    };
}
