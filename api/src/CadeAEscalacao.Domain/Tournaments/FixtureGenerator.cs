namespace CadeAEscalacao.Domain.Tournaments;

/// <summary>Monta a tabela de jogos. Não conhece o campeonato: só recebe equipes e devolve confrontos.</summary>
public static class FixtureGenerator
{
    /// <summary>
    /// Todos contra todos pelo método do círculo: uma equipe fica parada e as outras giram.
    /// Com número ímpar, uma equipe folga por rodada.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<(Guid Home, Guid Away)>> RoundRobin(IReadOnlyList<Guid> teams)
    {
        var circle = teams.Select(t => (Guid?)t).ToList();
        if (circle.Count % 2 == 1)
        {
            circle.Add(null);
        }

        var rounds = new List<IReadOnlyList<(Guid, Guid)>>();
        for (var round = 0; round < circle.Count - 1; round++)
        {
            var games = new List<(Guid, Guid)>();
            for (var i = 0; i < circle.Count / 2; i++)
            {
                if (circle[i] is { } first && circle[^(i + 1)] is { } second)
                {
                    // Alterna o mando da equipe parada; as outras já se alternam ao girar.
                    games.Add(i == 0 && round % 2 == 1 ? (second, first) : (first, second));
                }
            }

            rounds.Add(games);
            var last = circle[^1];
            circle.RemoveAt(circle.Count - 1);
            circle.Insert(1, last);
        }

        return rounds;
    }

    /// <summary>
    /// Primeira fase do mata-mata, com os melhores em lados opostos da chave. Se o número de equipes não for
    /// potência de 2, as primeiras folgam (<c>Away</c> nulo).
    /// </summary>
    /// <param name="avoid">Confrontos a evitar na primeira fase (ex.: equipes do mesmo grupo).</param>
    public static IReadOnlyList<(Guid Home, Guid? Away)> Bracket(IReadOnlyList<Guid> seeds, Func<Guid, Guid, bool> avoid)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(seeds.Count, 2);

        var order = new List<int> { 0 };
        while (order.Count < seeds.Count)
        {
            var size = order.Count * 2;
            order = [.. order.SelectMany(seed => new[] { seed, size - 1 - seed })];
        }

        // Em cada confronto, o de melhor colocação é o mandante e sempre existe.
        var games = order.Chunk(2)
            .Select(pair => (Best: pair.Min(), Worst: pair.Max()))
            .Select(g => (Home: seeds[g.Best], Away: g.Worst < seeds.Count ? seeds[g.Worst] : (Guid?)null))
            .ToList();

        bool Conflicts(Guid home, Guid? away) => away is { } a && avoid(home, a);
        for (var i = 0; i < games.Count; i++)
        {
            if (!Conflicts(games[i].Home, games[i].Away))
            {
                continue;
            }

            var other = games.FindIndex(g =>
                g.Away is not null && !Conflicts(games[i].Home, g.Away) && !Conflicts(g.Home, games[i].Away));
            if (other >= 0)
            {
                (games[i], games[other]) = ((games[i].Home, games[other].Away), (games[other].Home, games[i].Away));
            }
        }

        return games;
    }
}
