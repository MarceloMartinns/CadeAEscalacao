namespace CadeAEscalacao.Domain.Common;

public enum Modality
{
    Football11,
    Football7,
    Futsal,
    Volleyball,
    Basketball,
}

/// <summary>Posições de todas as modalidades. <see cref="ModalityRules"/> diz quais valem em cada uma.</summary>
public enum Position
{
    Goalkeeper,
    CenterBack,
    FullBack,
    DefensiveMidfielder,
    Midfielder,
    Winger,
    Forward,
    Fixo,
    Ala,
    Pivo,
    Setter,
    OutsideHitter,
    Opposite,
    MiddleBlocker,
    Libero,
    PointGuard,
    ShootingGuard,
    SmallForward,
    PowerForward,
    Center,
}

/// <summary>O que muda de uma modalidade para outra.</summary>
/// <param name="PlayersPerSide">Quantidade oficial por time; cada campeonato pode usar outra.</param>
/// <param name="AllowsDraw">Vôlei e basquete não têm empate.</param>
/// <param name="UsesFeet">O pé preferido importa. A mão importa em todas, por causa de goleiros e laterais.</param>
/// <param name="HasPenalties">Empate no mata-mata é decidido nos pênaltis.</param>
public sealed record ModalityRules(
    int PlayersPerSide,
    bool AllowsDraw,
    bool HasPenalties,
    bool UsesFeet,
    ScoringRule TeamScoring,
    IReadOnlyList<Position> Positions)
{
    private static readonly ScoringRule Football = new(3, 1, 0);

    private static readonly Dictionary<Modality, ModalityRules> All = new()
    {
        [Modality.Football11] = new(11, true, true, true, Football,
            [Position.Goalkeeper, Position.CenterBack, Position.FullBack, Position.DefensiveMidfielder, Position.Midfielder, Position.Winger, Position.Forward]),
        [Modality.Football7] = new(7, true, true, true, Football,
            [Position.Goalkeeper, Position.CenterBack, Position.Ala, Position.Midfielder, Position.Forward]),
        [Modality.Futsal] = new(5, true, true, true, Football,
            [Position.Goalkeeper, Position.Fixo, Position.Ala, Position.Pivo]),
        [Modality.Volleyball] = new(6, false, false, false, new(3, 0, 0, TieBreakWin: 2, TieBreakLoss: 1),
            [Position.Setter, Position.OutsideHitter, Position.Opposite, Position.MiddleBlocker, Position.Libero]),
        [Modality.Basketball] = new(5, false, false, false, new(2, 0, 1),
            [Position.PointGuard, Position.ShootingGuard, Position.SmallForward, Position.PowerForward, Position.Center]),
    };

    public static ModalityRules For(Modality modality) => All[modality];

    /// <summary>O placar é em gols, que têm autor.</summary>
    public bool HasScorers => HasPenalties;

    public void EnsurePositions(IEnumerable<Position> positions) =>
        Guard.Ensure(positions.All(Positions.Contains), "Há posição que não existe nesta modalidade.");

    public void EnsureScore(int scoreA, int scoreB) => EnsureScore(scoreA, scoreB, AllowsDraw);

    public static void EnsureScore(int scoreA, int scoreB, bool allowsDraw)
    {
        Guard.InRange(scoreA, 0, 300, "Placar");
        Guard.InRange(scoreB, 0, 300, "Placar");
        Guard.Ensure(allowsDraw || scoreA != scoreB, "Esta modalidade não tem empate.");
    }
}
