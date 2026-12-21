using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.GameDays;

public enum GameOutcome
{
    Win,
    Draw,
    Loss,
}

/// <summary>Como a pessoa foi em um jogo do campeonato.</summary>
/// <param name="Outcome">Nulo quando a pessoa não jogou.</param>
public sealed record RecentResult(DateOnly Date, GameOutcome? Outcome);

/// <summary>Saldo de quem jogou um jogo encerrado.</summary>
public sealed record PlayerResult(Guid PersonId, Guid GameDayId, DateOnly Date, int Difference);

/// <param name="Performance">Aproveitamento: pontos ganhos sobre os possíveis, de 0 a 100.</param>
/// <param name="RecentResults">Últimos jogos do campeonato, os mesmos para todos, do mais antigo ao mais recente.</param>
public sealed record RankingLine(
    int Place,
    Guid PersonId,
    int Points,
    int Games,
    int Wins,
    int Draws,
    int Losses,
    int Difference,
    decimal Performance,
    DateOnly? LastWin,
    IReadOnlyList<RecentResult> RecentResults);

/// <summary>Classificação por jogador, na ordem dos critérios da temporada.</summary>
public static class IndividualRanking
{
    private const int RecentResultsCount = 5;

    public static IReadOnlyList<RankingLine> Calculate(ScoringRule scoring, RankingRule ranking, IEnumerable<GameDay> gameDays)
    {
        var finished = gameDays.Where(d => d.Status == GameDayStatus.Finished).OrderBy(d => d.Date).ToList();
        var recentDates = finished.TakeLast(RecentResultsCount).Select(d => d.Date).ToList();

        var lines = ResultsOf(finished)
            .GroupBy(r => r.PersonId)
            .Select(g =>
            {
                var points = g.Sum(r => scoring.PointsFor(r.Difference));
                var outcomes = g.ToDictionary(r => r.Date, r => OutcomeOf(r.Difference));
                var wins = g.Where(r => r.Difference > 0).ToList();
                return new RankingLine(
                    0, g.Key, points, g.Count(), wins.Count, g.Count(r => r.Difference == 0), g.Count(r => r.Difference < 0),
                    g.Sum(r => r.Difference),
                    Math.Round(100m * points / (g.Count() * scoring.Win), 1, MidpointRounding.AwayFromZero),
                    wins.Count == 0 ? null : wins.Max(r => r.Date),
                    [.. recentDates.Select(d => new RecentResult(d, outcomes.TryGetValue(d, out var outcome) ? outcome : null))]);
            })
            .OrderBy(l => 0);
        var ordered = ranking.Criteria.Aggregate(lines, (current, c) => current.ThenByDescending(l => ValueOf(c, l, ranking.MinimumGames))).ToList();

        // Quem empata em todos os critérios divide a posição, e a seguinte pula: 1º, 2º, 2º, 4º.
        for (var i = 0; i < ordered.Count; i++)
        {
            var isTied = i > 0 && ranking.Criteria.All(c =>
                ValueOf(c, ordered[i], ranking.MinimumGames) == ValueOf(c, ordered[i - 1], ranking.MinimumGames));
            ordered[i] = ordered[i] with { Place = isTied ? ordered[i - 1].Place : i + 1 };
        }

        return ordered;
    }

    /// <summary>Valor do critério para comparar: o maior fica na frente.</summary>
    private static decimal ValueOf(RankingCriterion criterion, RankingLine line, int minimumGames) => criterion switch
    {
        RankingCriterion.Points => line.Points,
        RankingCriterion.Games => line.Games,
        RankingCriterion.Difference => line.Difference,
        RankingCriterion.Wins => line.Wins,
        RankingCriterion.Losses => -line.Losses,
        // Quem não tem o mínimo de jogos fica atrás de todos que têm.
        RankingCriterion.Performance => line.Games >= minimumGames ? line.Performance : line.Performance - 1_000_000,
        RankingCriterion.LastWin => line.LastWin?.DayNumber ?? -1,
        _ => throw new ArgumentOutOfRangeException(nameof(criterion)),
    };

    /// <summary>Resultado de cada pessoa em cada jogo encerrado.</summary>
    public static IEnumerable<PlayerResult> ResultsOf(IEnumerable<GameDay> gameDays) =>
        from day in gameDays
        where day.Status == GameDayStatus.Finished
        from entry in day.Entries
        where entry is { IsPlaying: true, PersonId: not null, Side: not null }
        select new PlayerResult(entry.PersonId!.Value, day.Id, day.Date, day.DifferenceFor(entry.Side!.Value));

    private static GameOutcome OutcomeOf(int difference) => difference switch
    {
        > 0 => GameOutcome.Win,
        0 => GameOutcome.Draw,
        _ => GameOutcome.Loss,
    };

    /// <summary>Presenças por pessoa nos últimos jogos encerrados, usadas para dar vaga a suplentes.</summary>
    public static IReadOnlyDictionary<Guid, int> RecentAppearances(IEnumerable<GameDay> gameDays, int recentGames) =>
        gameDays
            .Where(d => d.Status == GameDayStatus.Finished)
            .OrderByDescending(d => d.Date)
            .Take(recentGames)
            .SelectMany(d => d.Entries)
            .Where(e => e is { IsPlaying: true, PersonId: not null })
            .GroupBy(e => e.PersonId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
}
