using System.Globalization;
using System.Text;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Importer;

/// <param name="SeasonCode">Valor da coluna Temporada (ex.: 02_2026).</param>
/// <param name="Aliases">Nome na planilha → nome usado no sistema.</param>
/// <param name="Pairs">Duplas de mensalistas. Um nome sozinho é mensalista sem dupla.</param>
/// <param name="MemberAccounts">Nome no sistema → e-mail de quem já tem conta, além do presidente.</param>
internal sealed record ImportConfig(
    string Club,
    string Championship,
    Modality Modality,
    int PlayersPerSide,
    DayOfWeek MatchDay,
    SubstitutePolicy Substitutes,
    string SeasonCode,
    string SeasonName,
    DateOnly SeasonStart,
    DateOnly SeasonEnd,
    string PresidentName,
    IReadOnlyList<string> VicePresidentNames,
    string GamesFile,
    string RankingFile,
    string? CoachesFile,
    Dictionary<string, string> Aliases,
    string[][] Pairs,
    Dictionary<string, string>? MemberAccounts = null);

/// <param name="Name">Nulo para goleiro de aluguel ou nome em branco.</param>
internal sealed record SheetPlayer(string? Name, Side Side, int Difference);

internal sealed record SheetGame(DateOnly Date, IReadOnlyList<SheetPlayer> Players, string? Coach, (int Winner, int Loser)? Score)
{
    public int DifferenceA => Players.First(p => p.Side == Side.A).Difference;
}

internal sealed record SheetRanking(string Name, int Points, int Games, int Difference);

internal sealed record Sheet(
    IReadOnlyList<SheetGame> Games, IReadOnlyList<SheetRanking> Ranking, IReadOnlyDictionary<string, DateOnly> LastCoached, IReadOnlyList<string> Warnings);

internal static class SheetReader
{
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    public static Sheet Read(ImportConfig config, string folder)
    {
        var warnings = new List<string>();
        string? Name(string raw)
        {
            var name = raw.Trim();
            return name.Length == 0 || name.StartsWith("Goleiro de aluguel", StringComparison.OrdinalIgnoreCase)
                ? null
                : config.Aliases.GetValueOrDefault(name, name);
        }

        // Colunas: Data, Temporada, Time, Jogador, Resultado, Pontuação, Aproveitamento, Última Vitória, Saldo, Ordenamento
        var rows = ReadCsv(Path.Combine(folder, config.GamesFile)).Skip(1).Where(r => r.Count > 8 && r[1].Trim() == config.SeasonCode).ToList();
        warnings.AddRange(rows.Where(r => r[3].Trim().Length == 0).Select(r => $"{r[0]}: jogador sem nome no time {r[2]}; entra como não identificado."));

        var coaches = config.CoachesFile is null ? [] : ReadCoaches(Path.Combine(folder, config.CoachesFile), Name);
        var games = rows
            .GroupBy(r => ParseDate(r[0])!.Value)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var players = g.Select(r => new SheetPlayer(Name(r[3]), Enum.Parse<Side>(r[2].Trim()), int.Parse(r[8], Brazil))).ToList();
                var coach = coaches.Find(c => c.Date == g.Key);
                var difference = Math.Abs(players[0].Difference);
                var score = coach?.Score is { } s && s.Winner - s.Loser == difference ? coach.Score : null;
                if (coach?.Score is not null && score is null)
                {
                    warnings.Add($"{g.Key:dd/MM/yyyy}: o placar {coach.Score} não bate com o saldo {difference}; fica só o saldo.");
                }

                return new SheetGame(g.Key, players, coach?.Name, score);
            })
            .ToList();

        if (coaches.Where(c => c.Date > games[^1].Date && c.Date <= config.SeasonEnd).Select(c => c.Date).Distinct().ToList() is { Count: > 0 } missing)
        {
            warnings.Add($"A planilha de jogos para em {games[^1].Date:dd/MM/yyyy}, mas há escalações depois: "
                + string.Join(", ", missing.Order().Select(d => d.ToString("dd/MM", Brazil))) + ". Exporte de novo para trazer esses jogos.");
        }

        // Colunas: Colocação, Temporada, Jogador, Pontuação Geral, Total de jogos, Última Vitória, Aproveitamento, Saldo de Gols
        var ranking = ReadCsv(Path.Combine(folder, config.RankingFile)).Skip(1)
            .Where(r => r.Count > 7 && Name(r[2]) is not null)
            .Select(r => new SheetRanking(Name(r[2])!, int.Parse(r[3], Brazil), int.Parse(r[4], Brazil), int.Parse(r[7], Brazil)))
            .ToList();

        var lastCoached = coaches.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.Max(c => c.Date));
        return new Sheet(games, ranking, lastCoached, warnings);
    }

    // Colunas: Professor, Data, Semestre, Resultado, Placar (vencedor x perdedor)
    private static List<CoachRow> ReadCoaches(string path, Func<string, string?> name) =>
    [
        .. ReadCsv(path).Skip(1)
            .Where(r => r.Count > 4 && name(r[0]) is not null && ParseDate(r[1]) is not null && r[3].Trim().Length > 0)
            .Select(r => new CoachRow(name(r[0])!, ParseDate(r[1])!.Value, ParseScore(r[4]))),
    ];

    private static DateOnly? ParseDate(string text) =>
        DateOnly.TryParseExact(text.Trim(), ["dd/MM/yyyy", "d/M/yyyy", "d/MM/yyyy"], Brazil, DateTimeStyles.None, out var date) ? date : null;

    private static (int Winner, int Loser)? ParseScore(string text) =>
        text.Trim().Split('x') is [var a, var b] && int.TryParse(a, out var x) && int.TryParse(b, out var y) ? (Math.Max(x, y), Math.Min(x, y)) : null;

    private static List<List<string>> ReadCsv(string path)
    {
        var rows = new List<List<string>>();
        foreach (var line in File.ReadLines(path, Encoding.UTF8))
        {
            var (fields, field, quoted) = (new List<string>(), new StringBuilder(), false);
            foreach (var c in line)
            {
                if (c == '"')
                {
                    quoted = !quoted;
                }
                else if (c == ',' && !quoted)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            fields.Add(field.ToString());
            rows.Add(fields);
        }

        return rows;
    }

    private sealed record CoachRow(string Name, DateOnly Date, (int Winner, int Loser)? Score);
}
