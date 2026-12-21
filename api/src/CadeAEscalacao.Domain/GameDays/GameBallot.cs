using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.GameDays;

/// <summary>Estrelas, de 1 a 5, que alguém deu a um nome da escalação.</summary>
public sealed class BallotScore
{
    internal BallotScore(Guid entryId, int score)
    {
        EntryId = entryId;
        Score = score;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid EntryId { get; private init; }

    public int Score { get; private init; }
}

/// <summary>
/// Os votos de um jogador sobre um jogo: estrelas, craque e pereba. São secretos; só médias e totais aparecem.
/// Quem vota e quem recebe são nomes da escalação, e não pessoas, então ligar um jogador a uma conta não muda os votos.
/// Fica fora do <see cref="GameDay"/> para que duas pessoas possam votar ao mesmo tempo.
/// </summary>
public sealed class GameBallot : AggregateRoot
{
    private readonly List<BallotScore> _scores = [];

    private GameBallot(Guid gameDayId, Guid voterEntryId)
    {
        GameDayId = gameDayId;
        VoterEntryId = voterEntryId;
    }

    public Guid GameDayId { get; private init; }

    public Guid VoterEntryId { get; private init; }

    /// <summary>Craque da partida.</summary>
    public Guid? BestEntryId { get; private init; }

    /// <summary>Pereba da partida.</summary>
    public Guid? WorstEntryId { get; private init; }

    public IReadOnlyList<BallotScore> Scores => _scores;

    /// <summary>Data em que a votação fecha: a do jogo seguinte do campeonato. Nulo enquanto ele não existe.</summary>
    public static DateOnly? ClosesOn(GameDay day, IEnumerable<GameDay> championshipDays) => championshipDays
        .Where(d => d.Date > day.Date && d.Status != GameDayStatus.Cancelled)
        .Min(d => (DateOnly?)d.Date);

    /// <summary>Dá para votar do fim do jogo até a véspera do seguinte.</summary>
    public static bool IsOpen(GameDay day, DateOnly? closesOn, DateOnly today) =>
        day.Status == GameDayStatus.Finished && (closesOn is null || today < closesOn);

    /// <summary>Quem ainda pode votar no jogo só vê o resultado depois do próprio voto.</summary>
    public static bool IsResultHiddenFrom(
        Guid personId, GameDay day, IEnumerable<GameDay> championshipDays, IEnumerable<GameBallot> dayBallots, DateOnly today) =>
        day.FindByPerson(personId) is { IsPlaying: true } entry
        && IsOpen(day, ClosesOn(day, championshipDays), today)
        && dayBallots.All(b => b.VoterEntryId != entry.Id);

    /// <summary>Média das estrelas que um nome da escalação recebeu no jogo, sem arredondar. Nula se ninguém deu nota.</summary>
    public static decimal? AverageOf(IEnumerable<GameBallot> dayBallots, Guid entryId) =>
        dayBallots.SelectMany(b => b._scores).Where(s => s.EntryId == entryId).Average(s => (decimal?)s.Score);

    /// <summary>Vota. O voto é definitivo: nada é obrigatório, mas ele não pode ficar vazio.</summary>
    public static GameBallot Cast(
        GameDay day, Guid voterEntryId, IReadOnlyDictionary<Guid, int> scores, Guid? bestEntryId, Guid? worstEntryId)
    {
        Guard.Ensure(day.Status == GameDayStatus.Finished, "A votação só abre quando o jogo termina.");
        Guard.Ensure(day.GetEntry(voterEntryId) is { IsPlaying: true, PersonId: not null }, "Só quem jogou pode votar.");

        var targets = scores.Keys.Concat(new[] { bestEntryId, worstEntryId }.OfType<Guid>()).ToHashSet();
        Guard.Ensure(targets.Count > 0, "Dê pelo menos uma nota ou escolha o craque ou o pereba.");
        Guard.Ensure(!targets.Contains(voterEntryId), "Você não pode votar em si.");
        Guard.Ensure(targets.All(id => day.GetEntry(id).IsPlaying), "Só quem jogou recebe votos.");
        Guard.Ensure(bestEntryId is null || bestEntryId != worstEntryId, "O craque e o pereba precisam ser pessoas diferentes.");

        var ballot = new GameBallot(day.Id, voterEntryId) { BestEntryId = bestEntryId, WorstEntryId = worstEntryId };
        foreach (var (entryId, score) in scores)
        {
            Guard.InRange(score, 1, 5, "Estrelas");
            ballot._scores.Add(new BallotScore(entryId, score));
        }

        return ballot;
    }

    /// <summary>Os mais votados e quantos votos tiveram. Empate dá mais de um; sem votos, a lista é vazia.</summary>
    public static (IReadOnlyList<Guid> EntryIds, int Votes) MostVoted(IEnumerable<GameBallot> ballots, Func<GameBallot, Guid?> choice)
    {
        var votes = ballots.Select(choice).OfType<Guid>().CountBy(id => id).ToList();
        var top = votes.Count == 0 ? 0 : votes.Max(v => v.Value);
        return ([.. votes.Where(v => v.Value == top).Select(v => v.Key)], top);
    }
}
