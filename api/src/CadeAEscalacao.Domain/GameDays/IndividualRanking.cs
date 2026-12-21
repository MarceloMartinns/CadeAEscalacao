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

/// <summary>Classificação por jogador. Desempate: mais jogos, melhor saldo e vitória mais recente.</summary>
public static class IndividualRanking
{
    private const int RecentResultsCount = 5;

    public static IReadOnlyList<RankingLine> Calculate(ScoringRule scoring, IEnumerable<GameDay> gameDays)
    {
        var finished = gameDays.Where(d => d.Status == GameDayStatus.Finished).OrderBy(d => d.Date).ToList();
        var recentDates = finished.TakeLast(RecentResultsCount).Select(d => d.Date).ToList();

        return
        [
            .. ResultsOf(finished)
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
                .OrderByDescending(l => l.Points)
                .ThenByDescending(l => l.Games)
                .ThenByDescending(l => l.Difference)
                .ThenByDescending(l => l.LastWin)
                .ThenBy(l => l.PersonId)
                .Select((line, index) => line with { Place = index + 1 }),
        ];
    }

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
