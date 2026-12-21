using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Championships;

/// <summary>O que pode decidir a posição de um jogador na classificação.</summary>
public enum RankingCriterion
{
    Points,

    /// <summary>Mais jogos: valoriza a frequência.</summary>
    Games,

    /// <summary>Melhor saldo de gols, sets ou pontos.</summary>
    Difference,
    Wins,

    /// <summary>Menos derrotas.</summary>
    Losses,

    /// <summary>Maior aproveitamento, com quem tem o mínimo de jogos na frente.</summary>
    Performance,

    /// <summary>Vitória mais recente.</summary>
    LastWin,
}

/// <summary>Critérios da classificação, na ordem em que valem. Quem empata em todos divide a posição.</summary>
/// <param name="MinimumGames">Jogos para o aproveitamento valer. Só conta com <see cref="RankingCriterion.Performance"/> na lista.</param>
public sealed record RankingRule(IReadOnlyList<RankingCriterion> Criteria, int MinimumGames = RankingRule.DefaultMinimumGames)
{
    public const int DefaultMinimumGames = 5;

    /// <summary>Valoriza quem vai sempre: pontos, jogos e saldo.</summary>
    public static readonly RankingRule Default = new([RankingCriterion.Points, RankingCriterion.Games, RankingCriterion.Difference]);

    public bool Equals(RankingRule? other) =>
        other is not null && MinimumGames == other.MinimumGames && Criteria.SequenceEqual(other.Criteria);

    public override int GetHashCode() => Criteria.Aggregate(MinimumGames, HashCode.Combine);

    /// <summary>Confere a regra. Sem aproveitamento, o mínimo de jogos volta ao padrão, porque não vale nada.</summary>
    internal RankingRule Normalized()
    {
        Guard.Ensure(Criteria is { Count: > 0 }, "Escolha pelo menos um critério para a classificação.");
        Guard.Ensure(Criteria.Distinct().Count() == Criteria.Count, "Cada critério da classificação só pode aparecer uma vez.");
        Guard.Ensure(Criteria.All(Enum.IsDefined), "Critério de classificação inválido.");
        if (!Criteria.Contains(RankingCriterion.Performance))
        {
            return this with { MinimumGames = DefaultMinimumGames };
        }

        Guard.InRange(MinimumGames, 1, 100, "Mínimo de jogos");
        return this;
    }
}
