using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Importer;

/// <summary>Tudo que a importação cria, montado com as mesmas regras de domínio do sistema.</summary>
internal sealed record ImportPlan(
    IReadOnlyList<Person> NewPeople,
    Club Club,
    Championship Championship,
    IReadOnlyList<GameDay> GameDays,
    IReadOnlyDictionary<Guid, string> Names)
{
    /// <param name="accounts">Nome no sistema → pessoa que já tem conta. Os outros entram sem conta.</param>
    public static ImportPlan Build(ImportConfig config, Sheet sheet, IReadOnlyDictionary<string, Person> accounts)
    {
        var regulars = config.Pairs.SelectMany(p => p).ToList();
        var people = regulars
            .Concat(sheet.Games.SelectMany(g => g.Players).Select(p => p.Name).OfType<string>())
            .Append(config.PresidentName)
            .Concat(config.VicePresidentNames)
            .Concat(accounts.Keys)
            .Distinct()
            .ToDictionary(
                name => name,
                name => accounts.GetValueOrDefault(name) ?? Person.CreateWithoutAccount(name));
        PlayerKind KindOf(string name) => regulars.Contains(name) ? PlayerKind.Regular : PlayerKind.OccasionalSubstitute;

        var club = Club.Create(new ClubProfile(config.Club, config.Club, ["#166534"], "BR", null, [config.Modality], IsPublic: true), people[config.PresidentName].Id);
        foreach (var (name, person) in people.Where(p => p.Key != config.PresidentName))
        {
            club.AddMember(person.Id);
        }

        foreach (var name in config.VicePresidentNames)
        {
            club.ElectVicePresident(people[name].Id);
        }

        club.SetRegulars([.. regulars.Select(name => people[name].Id)]);

        var championship = Championship.Create(club, config.Modality, new ChampionshipSettings(
            config.Championship, config.PlayersPerSide, config.MatchDay, null, null, ScoringRule.Default, config.Substitutes));
        championship.AddSeason(config.SeasonName, config.SeasonStart, config.SeasonEnd);

        // Na fila de quem escala, primeiro quem está há mais tempo sem escalar.
        championship.ReorderRotation([.. regulars.OrderBy(n => sheet.LastCoached.GetValueOrDefault(n)).ThenBy(regulars.IndexOf).Select(n => people[n].Id)]);

        foreach (var pair in config.Pairs.Where(p => p.Length == 2))
        {
            championship.CreatePair(club, people[pair[0]].Id, people[pair[1]].Id);
        }

        var days = sheet.Games.Select(game =>
        {
            var difference = game.DifferenceA;
            (int A, int B)? score = game.Score is { } s ? (difference >= 0 ? (s.Winner, s.Loser) : (s.Loser, s.Winner)) : null;
            return GameDay.Import(
                championship, game.Date,
                game.Players.Select(p => p.Name is null
                    ? new ImportedPlayer(null, null, p.Side)
                    : new ImportedPlayer(people[p.Name].Id, KindOf(p.Name), p.Side)),
                game.Coach is { } coach && people.TryGetValue(coach, out var person) ? person.Id : null,
                difference, score);
        }).ToList();

        return new ImportPlan(
            [.. people.Values.Where(p => !p.HasAccount)], club, championship, days, people.ToDictionary(p => p.Value.Id, p => p.Key));
    }

    /// <summary>Mostra a classificação calculada pelo sistema e o que difere da planilha.</summary>
    public void Print(Sheet sheet)
    {
        var ranking = IndividualRanking.Calculate(Championship.Scoring, RankingRule.Default, GameDays);
        Console.WriteLine($"{Club.Name} / {Championship.Name}: {GameDays.Count} jogos, {Names.Count} pessoas, {GameDays.Count(d => d.ScoreA is not null)} placares");
        var vices = Club.Members.Where(m => m.Role == ClubRole.VicePresident).Select(m => Names[m.PersonId]).ToList();
        Console.WriteLine($"Presidente: {Names[Club.PresidentId]}. Vices: {(vices.Count == 0 ? "nenhum" : string.Join(", ", vices))}.");
        foreach (var line in ranking)
        {
            Console.WriteLine($"{line.Place,3} {Names[line.PersonId],-18} {line.Points,3} pts {line.Games,3} J {line.Difference,4} SG {line.Performance,6}%");
        }

        var expected = sheet.Ranking.ToDictionary(r => r.Name);
        var differences = ranking
            .Where(l => !expected.TryGetValue(Names[l.PersonId], out var e) || (e.Points, e.Games, e.Difference) != (l.Points, l.Games, l.Difference))
            .Select(l => $"{Names[l.PersonId]}: calculado {l.Points}/{l.Games}/{l.Difference}, planilha {expected.GetValueOrDefault(Names[l.PersonId])}")
            .ToList();
        var order = ranking.Select(l => Names[l.PersonId]).SequenceEqual(sheet.Ranking.Select(r => r.Name));
        Console.WriteLine($"\nConferência com a planilha: {differences.Count} diferenças em pontos, jogos e saldo; ordem {(order ? "igual" : "diferente")}.");
        foreach (var text in differences.Concat(sheet.Warnings))
        {
            Console.WriteLine("- " + text);
        }
    }
}
