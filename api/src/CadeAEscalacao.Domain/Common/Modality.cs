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
    Fixo,
    RightAla,
    LeftAla,
    Pivo,
    CenterBack,
    RightBack,
    LeftBack,
    DefensiveMidfielder,
    Midfielder,
    AttackingMidfielder,
    RightMidfielder,
    LeftMidfielder,
    RightWinger,
    LeftWinger,
    SecondStriker,
    Forward,
    CenterForward,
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

/// <summary>Posição numa modalidade: a mesma pessoa pode ser goleiro no futsal e zagueiro no futebol 11.</summary>
public readonly record struct SportPosition(Modality Modality, Position Position)
{
    /// <summary>Confere se cada posição existe na modalidade dela e se a modalidade está entre as escolhidas. Tira as repetidas.</summary>
    public static List<SportPosition> Validate(IEnumerable<SportPosition> positions, IReadOnlyCollection<Modality> modalities)
    {
        List<SportPosition> distinct = [.. positions.Distinct()];
        Guard.Ensure(distinct.All(p => modalities.Contains(p.Modality)), "Há posição de uma modalidade que não foi escolhida.");
        Guard.Ensure(distinct.All(p => ModalityRules.For(p.Modality).Positions.Contains(p.Position)), "Há posição que não existe na modalidade.");
        return distinct;
    }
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
            [
                Position.Goalkeeper, Position.RightBack, Position.LeftBack, Position.CenterBack, Position.DefensiveMidfielder, Position.Midfielder,
                Position.AttackingMidfielder, Position.RightMidfielder, Position.LeftMidfielder, Position.RightWinger, Position.LeftWinger,
                Position.SecondStriker, Position.CenterForward,
            ]),
        [Modality.Football7] = new(7, true, true, true, Football,
            [
                Position.Goalkeeper, Position.Fixo, Position.CenterBack, Position.RightBack, Position.LeftBack, Position.DefensiveMidfielder,
                Position.Midfielder, Position.RightAla, Position.LeftAla, Position.Forward, Position.Pivo,
            ]),
        [Modality.Futsal] = new(5, true, true, true, Football,
            [Position.Goalkeeper, Position.Fixo, Position.RightAla, Position.LeftAla, Position.Pivo]),
        [Modality.Volleyball] = new(6, false, false, false, new(3, 0, 0, TieBreakWin: 2, TieBreakLoss: 1),
            [Position.Setter, Position.OutsideHitter, Position.Opposite, Position.MiddleBlocker, Position.Libero]),
        [Modality.Basketball] = new(5, false, false, false, new(2, 0, 1),
            [Position.PointGuard, Position.ShootingGuard, Position.SmallForward, Position.PowerForward, Position.Center]),
    };

    public static ModalityRules For(Modality modality) => All[modality];

    /// <summary>O placar é em gols, que têm autor e assistência, e há cartões.</summary>
    public bool HasPlayerStats => HasPenalties;

    public void EnsureScore(int scoreA, int scoreB) => EnsureScore(scoreA, scoreB, AllowsDraw);

    public static void EnsureScore(int scoreA, int scoreB, bool allowsDraw)
    {
        Guard.InRange(scoreA, 0, 300, "Placar");
        Guard.InRange(scoreB, 0, 300, "Placar");
        Guard.Ensure(allowsDraw || scoreA != scoreB, "Esta modalidade não tem empate.");
    }
}
