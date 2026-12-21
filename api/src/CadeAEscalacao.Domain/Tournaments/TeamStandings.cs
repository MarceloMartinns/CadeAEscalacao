using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Tournaments;

public sealed record StandingLine(
    int Place,
    Guid TeamId,
    int Points,
    int Games,
    int Wins,
    int Draws,
    int Losses,
    int ScoreFor,
    int ScoreAgainst)
{
    public int Difference => ScoreFor - ScoreAgainst;
}

/// <summary>Classificação por equipe. Desempate: vitórias, saldo e gols (ou pontos, ou sets) a favor.</summary>
public static class TeamStandings
{
    public static IReadOnlyList<StandingLine> Calculate(
        ScoringRule scoring, IReadOnlyList<Guid> teamIds, IEnumerable<Fixture> fixtures)
    {
        var results = fixtures
            .Where(f => f.HasResult)
            .SelectMany(f => new[]
            {
                (TeamId: f.HomeTeamId!.Value, For: f.HomeScore!.Value, Against: f.AwayScore!.Value),
                (TeamId: f.AwayTeamId!.Value, For: f.AwayScore!.Value, Against: f.HomeScore!.Value),
            })
            .ToLookup(r => r.TeamId);

        return
        [
            .. teamIds
                .Select(id => new StandingLine(
                    0, id,
                    results[id].Sum(r => scoring.PointsFor(r.For - r.Against)),
                    results[id].Count(),
                    results[id].Count(r => r.For > r.Against),
                    results[id].Count(r => r.For == r.Against),
                    results[id].Count(r => r.For < r.Against),
                    results[id].Sum(r => r.For),
                    results[id].Sum(r => r.Against)))
                .OrderByDescending(l => l.Points)
                .ThenByDescending(l => l.Wins)
                .ThenByDescending(l => l.Difference)
                .ThenByDescending(l => l.ScoreFor)
                .Select((line, index) => line with { Place = index + 1 }),
        ];
    }
}
