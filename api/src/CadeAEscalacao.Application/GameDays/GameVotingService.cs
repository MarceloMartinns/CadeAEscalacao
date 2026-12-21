using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Application.GameDays;

/// <param name="Average">Média das estrelas, ou nulo se ninguém deu nota.</param>
/// <param name="IsBest">Está entre os mais votados para craque.</param>
/// <param name="IsWorst">Está entre os mais votados para pereba.</param>
public sealed record VotingResult(decimal? Average, int Scores, int BestVotes, int WorstVotes, bool IsBest, bool IsWorst);

/// <param name="Person">Nulo para goleiro de aluguel ou nome não identificado na planilha.</param>
/// <param name="MyScore">As estrelas que eu dei. As dos outros nunca saem da API.</param>
/// <param name="Result">Nulo enquanto eu ainda posso votar e não votei.</param>
public sealed record VotingEntry(Guid Id, PersonDto? Person, Side? Side, int? MyScore, VotingResult? Result);

/// <param name="ClosesOn">Data do próximo jogo, quando a votação fecha. Nulo se ele ainda não foi aberto.</param>
public sealed record GameVoting(
    bool IsOpen,
    DateOnly? ClosesOn,
    bool CanVote,
    bool HasVoted,
    int Ballots,
    Guid? MyEntryId,
    Guid? MyBestEntryId,
    Guid? MyWorstEntryId,
    IReadOnlyList<VotingEntry> Entries);

/// <param name="People">Os mais votados; mais de um quando há empate. Nulo é goleiro de aluguel ou nome não identificado.</param>
public sealed record Award(IReadOnlyList<PersonDto?> People, int Votes);

/// <param name="IsOpen">A votação ainda não fechou, então o resultado pode mudar.</param>
public sealed record GameAwards(Guid GameDayId, DateOnly Date, bool IsOpen, Award Best, Award Worst);

/// <param name="Years">Anos com jogos encerrados, do mais recente ao mais antigo.</param>
/// <param name="Games">Só jogos com voto para craque ou pereba, em ordem de data.</param>
/// <param name="HiddenGames">Jogos em que eu ainda posso votar: o resultado só aparece depois.</param>
public sealed record ChampionshipAwards(int Year, IReadOnlyList<int> Years, IReadOnlyList<GameAwards> Games, int HiddenGames);

public sealed record EntryScore(Guid EntryId, int Score);

/// <summary>Votação de um jogo encerrado: estrelas, craque e pereba.</summary>
public sealed class GameVotingService(
    ClubAccess access,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    IGameBallotRepository ballots,
    IPersonRepository people,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<GameVoting> GetAsync(Guid gameDayId, CancellationToken ct)
    {
        var (day, myEntryId, closesOn) = await LoadAsync(gameDayId, ct);
        var all = await ballots.ListByGamesAsync([gameDayId], ct);
        var mine = all.FirstOrDefault(b => b.VoterEntryId == myEntryId);
        var isOpen = IsOpen(day, closesOn);
        var canVote = isOpen && myEntryId is not null;
        var playing = day.Entries.Where(e => e.IsPlaying).ToList();
        var names = await people.NamesAsync(playing.Select(e => e.PersonId).OfType<Guid>(), images, ct);

        var scores = all.SelectMany(b => b.Scores).ToLookup(s => s.EntryId, s => s.Score);
        var best = all.Select(b => b.BestEntryId).OfType<Guid>().CountBy(id => id).ToDictionary();
        var worst = all.Select(b => b.WorstEntryId).OfType<Guid>().CountBy(id => id).ToDictionary();
        var (topBest, topWorst) = (GameBallot.MostVoted(all, b => b.BestEntryId).EntryIds, GameBallot.MostVoted(all, b => b.WorstEntryId).EntryIds);

        VotingResult ResultOf(Guid id) => new(
            GameBallot.AverageOf(all, id) is { } average ? Math.Round(average, 1, MidpointRounding.AwayFromZero) : null,
            scores[id].Count(), best.GetValueOrDefault(id), worst.GetValueOrDefault(id), topBest.Contains(id), topWorst.Contains(id));

        return new GameVoting(
            isOpen, closesOn, canVote, mine is not null, all.Count, myEntryId, mine?.BestEntryId, mine?.WorstEntryId,
            [
                .. playing
                    .Select(e => new VotingEntry(
                        e.Id, e.PersonId is { } personId ? names[personId] : null, e.Side,
                        mine?.Scores.FirstOrDefault(s => s.EntryId == e.Id)?.Score,
                        canVote && mine is null ? null : ResultOf(e.Id)))
                    .OrderBy(e => e.Side).ThenBy(e => e.Person is null).ThenBy(e => e.Person?.Name),
            ]);
    }

    public async Task VoteAsync(
        Guid gameDayId, IReadOnlyList<EntryScore> scores, Guid? bestEntryId, Guid? worstEntryId, CancellationToken ct)
    {
        var (day, myEntryId, closesOn) = await LoadAsync(gameDayId, ct);
        if (myEntryId is not { } voterId)
        {
            throw new ForbiddenException("Só quem jogou pode votar.");
        }

        if ((await ballots.ListByGamesAsync([gameDayId], ct)).Any(b => b.VoterEntryId == voterId))
        {
            throw new DomainException("Você já votou neste jogo, e o voto não pode ser mudado.");
        }

        var ballot = GameBallot.Cast(
            day, voterId, scores.DistinctBy(s => s.EntryId).ToDictionary(s => s.EntryId, s => s.Score), bestEntryId, worstEntryId);
        if (!IsOpen(day, closesOn))
        {
            throw new DomainException("A votação deste jogo já fechou.");
        }

        ballots.Add(ballot);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Craques e perebas de cada jogo de um ano. Sem o ano, vale o do jogo mais recente.</summary>
    public async Task<ChampionshipAwards> AwardsAsync(Guid championshipId, int? year, CancellationToken ct)
    {
        var championship = await championships.GetAsync(championshipId, ct);
        var (_, me) = await access.MemberAsync(championship.ClubId, ct);
        var days = await gameDays.ListByChampionshipsAsync([championshipId], ct);
        var finished = days.Where(d => d.Status == GameDayStatus.Finished).OrderBy(d => d.Date).ToList();
        var shownYear = year ?? finished.LastOrDefault()?.Date.Year ?? clock.Today().Year;
        var shown = finished.Where(d => d.Date.Year == shownYear).ToList();
        var byGame = (await ballots.ListByGamesAsync([.. shown.Select(d => d.Id)], ct)).ToLookup(b => b.GameDayId);

        // A mesma regra do jogo: quem ainda pode votar não vê o resultado.
        var hidden = shown.Where(d => GameBallot.IsResultHiddenFrom(me, d, days, byGame[d.Id], clock.Today())).ToHashSet();
        var results = shown.Where(d => !hidden.Contains(d)).Select(day => (
            Day: day,
            Best: GameBallot.MostVoted(byGame[day.Id], b => b.BestEntryId),
            Worst: GameBallot.MostVoted(byGame[day.Id], b => b.WorstEntryId))).Where(r => r.Best.Votes + r.Worst.Votes > 0).ToList();
        var names = await people.NamesAsync(
            results.SelectMany(r => r.Best.EntryIds.Concat(r.Worst.EntryIds).Select(id => r.Day.GetEntry(id).PersonId)).OfType<Guid>(), images, ct);

        Award AwardOf(GameDay day, (IReadOnlyList<Guid> EntryIds, int Votes) top) => new(
            [.. top.EntryIds.Select(id => day.GetEntry(id).PersonId is { } personId ? names[personId] : null).OrderBy(p => p?.Name)], top.Votes);

        return new ChampionshipAwards(
            shownYear,
            [.. finished.Select(d => d.Date.Year).Distinct().OrderDescending()],
            [.. results.Select(r => new GameAwards(
                r.Day.Id, r.Day.Date, IsOpen(r.Day, GameBallot.ClosesOn(r.Day, days)), AwardOf(r.Day, r.Best), AwardOf(r.Day, r.Worst)))],
            hidden.Count);
    }

    private static Guid? MyEntryId(GameDay day, Guid me) => day.FindByPerson(me) is { IsPlaying: true } entry ? entry.Id : null;

    private bool IsOpen(GameDay day, DateOnly? closesOn) => GameBallot.IsOpen(day, closesOn, clock.Today());

    private async Task<(GameDay Day, Guid? MyEntryId, DateOnly? ClosesOn)> LoadAsync(Guid gameDayId, CancellationToken ct)
    {
        var day = await gameDays.GetAsync(gameDayId, ct);
        var championship = await championships.GetAsync(day.ChampionshipId, ct);
        var (_, me) = await access.MemberAsync(championship.ClubId, ct);
        var days = await gameDays.ListByChampionshipsAsync([championship.Id], ct);
        return (day, MyEntryId(day, me), GameBallot.ClosesOn(day, days));
    }
}
