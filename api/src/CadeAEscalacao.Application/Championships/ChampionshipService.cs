using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;

namespace CadeAEscalacao.Application.Championships;

public sealed record ChampionshipRequest(
    string Name,
    Modality Modality,
    int PlayersPerSide,
    DayOfWeek MatchDay,
    TimeOnly? StartTime,
    string? Location,
    ScoringRule Scoring,
    SubstitutePolicy Substitutes,
    TeamLook? TeamA = null,
    TeamLook? TeamB = null)
{
    public ChampionshipSettings ToSettings() => new(Name, PlayersPerSide, MatchDay, StartTime, Location, Scoring, Substitutes, TeamA, TeamB);
}

/// <param name="Season">Primeira temporada: define o início e o fim do campeonato.</param>
public sealed record CreateChampionshipRequest(ChampionshipRequest Settings, SeasonRequest Season);

public sealed record ChampionshipSummary(Guid Id, Guid ClubId, string Name, Modality Modality, int RosterCount);

/// <param name="Rating">Nota da diretoria. Nula para quem não é da diretoria.</param>
public sealed record RosterPlayerDto(
    PersonDto Person, PlayerKind Kind, IReadOnlyList<Position> Positions, int? Rating, Guid? PartnerId, int? RotationOrder);

public sealed record PairDto(Guid Id, Guid FirstId, Guid SecondId);

/// <param name="HasStarted">Depois que começa, os critérios da classificação não mudam mais.</param>
public sealed record SeasonDto(Guid Id, string Name, DateOnly StartsOn, DateOnly EndsOn, RankingRule Ranking, bool HasStarted);

public sealed record ChampionshipDetails(
    Guid Id,
    Guid ClubId,
    string ClubName,
    bool IsBoard,
    bool IsPresident,
    Guid MyId,
    ChampionshipRequest Settings,
    bool AllowsDraw,
    IReadOnlyList<Position> AvailablePositions,
    IReadOnlyList<RosterPlayerDto> Roster,
    IReadOnlyList<PairDto> Pairs,
    IReadOnlyList<Guid> Rotation,
    IReadOnlyList<SeasonDto> Seasons);

public sealed record PlayerRequest(PlayerKind Kind, IReadOnlyList<Position> Positions, int? Rating);

/// <param name="Ranking">Nulo: na criação usa o padrão; na edição mantém o que está.</param>
public sealed record SeasonRequest(string Name, DateOnly StartsOn, DateOnly EndsOn, RankingRule? Ranking = null);

public sealed record RankingRow(
    int Place, PersonDto Person, bool IsSubstitute, int Points, int Games, int Wins, int Draws, int Losses,
    int Difference, decimal Performance, DateOnly? LastWin, IReadOnlyList<RecentResult> RecentResults);

public sealed record HistoryGame(Guid Id, DateOnly Date);

/// <param name="Results">Pontos por jogo, pelo id do jogo. Quem não jogou fica de fora.</param>
public sealed record HistoryRow(PersonDto Person, int Points, IReadOnlyDictionary<Guid, int> Results);

/// <summary>Pontos de cada pessoa em cada jogo, com as pessoas na ordem da classificação.</summary>
public sealed record ChampionshipHistory(IReadOnlyList<HistoryGame> Games, IReadOnlyList<HistoryRow> Rows);

public sealed class ChampionshipService(
    ClubAccess access, IChampionshipRepository championships, IGameDayRepository gameDays, IPersonRepository people, IImageStorage images, IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<ChampionshipSummary>> ListAsync(Guid clubId, CancellationToken ct)
    {
        await access.MemberAsync(clubId, ct);
        return
        [
            .. (await championships.ListByClubsAsync([clubId], ct))
                .OrderBy(c => c.Name)
                .Select(c => new ChampionshipSummary(c.Id, c.ClubId, c.Name, c.Modality, c.Roster.Count)),
        ];
    }

    public async Task<ChampionshipDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var championship = await championships.GetAsync(id, ct);
        var (club, me) = await access.MemberAsync(championship.ClubId, ct);
        var isBoard = club.IsBoard(me);
        var names = await people.NamesAsync(championship.Roster.Select(p => p.PersonId), images, ct);
        var rules = ModalityRules.For(championship.Modality);

        return new ChampionshipDetails(
            championship.Id, club.Id, club.Name, isBoard, club.IsPresident(me), me,
            new ChampionshipRequest(
                championship.Name, championship.Modality, championship.PlayersPerSide, championship.MatchDay, championship.StartTime,
                championship.Location, championship.Scoring, championship.Substitutes, championship.TeamA, championship.TeamB),
            rules.AllowsDraw, rules.Positions,
            [
                .. championship.Roster
                    .Select(p => new RosterPlayerDto(
                        names[p.PersonId], p.Kind, p.Positions, isBoard ? p.Rating : null, championship.PartnerOf(p.PersonId), p.RotationOrder))
                    .OrderBy(p => p.Kind).ThenBy(p => p.Person.Name),
            ],
            [.. championship.Pairs.Select(p => new PairDto(p.Id, p.FirstId, p.SecondId))],
            championship.CoachRotation,
            [.. championship.Seasons.OrderByDescending(s => s.StartsOn).Select(s => new SeasonDto(s.Id, s.Name, s.StartsOn, s.EndsOn, s.Ranking, s.HasStarted(clock.Today())))]);
    }

    public async Task<Guid> CreateAsync(Guid clubId, CreateChampionshipRequest request, CancellationToken ct)
    {
        (await access.BoardAsync(clubId, ct)).Club.EnsurePlays(request.Settings.Modality);
        var championship = Championship.Create(clubId, request.Settings.Modality, request.Settings.ToSettings());
        championship.AddSeason(request.Season.Name, request.Season.StartsOn, request.Season.EndsOn, request.Season.Ranking);
        championships.Add(championship);
        await unitOfWork.SaveAsync(ct);
        return championship.Id;
    }

    /// <summary>Muda as configurações. A modalidade é fixa, porque posições e regras dependem dela.</summary>
    public Task ConfigureAsync(Guid id, ChampionshipRequest request, CancellationToken ct) =>
        ManageAsync(id, c => c.Configure(request.ToSettings()), ct);

    public async Task AddPlayerAsync(Guid id, Guid personId, PlayerKind kind, CancellationToken ct)
    {
        var championship = await championships.GetAsync(id, ct);
        var (club, _) = await access.BoardAsync(championship.ClubId, ct);
        if (!club.IsMember(personId))
        {
            throw new DomainException("Só membros do clube podem entrar no elenco.");
        }

        championship.AddPlayer(personId, kind);
        await UpdateOpenGamesAsync(championship, ct);
        await unitOfWork.SaveAsync(ct);
    }

    public Task UpdatePlayerAsync(Guid id, Guid personId, PlayerRequest request, CancellationToken ct) =>
        ManageRosterAsync(id, c => c.UpdatePlayer(personId, request.Kind, request.Positions, request.Rating), ct);

    public Task RemovePlayerAsync(Guid id, Guid personId, CancellationToken ct) =>
        ManageAsync(id, c => c.RemovePlayer(personId), ct);

    public Task CreatePairAsync(Guid id, Guid firstId, Guid secondId, CancellationToken ct) =>
        ManageRosterAsync(id, c => c.CreatePair(firstId, secondId), ct);

    public Task DissolvePairAsync(Guid id, Guid pairId, CancellationToken ct) => ManageAsync(id, c => c.DissolvePair(pairId), ct);

    public Task ReorderRotationAsync(Guid id, IReadOnlyList<Guid> personIds, CancellationToken ct) =>
        ManageAsync(id, c => c.ReorderRotation(personIds), ct);

    public Task AddSeasonAsync(Guid id, SeasonRequest request, CancellationToken ct) =>
        ManageAsync(id, c => c.AddSeason(request.Name, request.StartsOn, request.EndsOn, request.Ranking), ct);

    public Task UpdateSeasonAsync(Guid id, Guid seasonId, SeasonRequest request, CancellationToken ct) =>
        ManageAsync(id, c => c.UpdateSeason(seasonId, request.Name, request.StartsOn, request.EndsOn, request.Ranking, clock.Today()), ct);

    public Task RemoveSeasonAsync(Guid id, Guid seasonId, CancellationToken ct) => ManageAsync(id, c => c.RemoveSeason(seasonId), ct);

    /// <summary>Classificação de uma temporada, ou de todos os jogos quando ela não é informada.</summary>
    public async Task<IReadOnlyList<RankingRow>> RankingAsync(Guid id, Guid? seasonId, CancellationToken ct)
    {
        var (championship, days, lines, names) = await FinishedGamesAsync(id, seasonId, ct);
        return
        [
            .. lines.Select(l => new RankingRow(
                l.Place, names[l.PersonId], championship.FindPlayer(l.PersonId)?.Kind != PlayerKind.Regular,
                l.Points, l.Games, l.Wins, l.Draws, l.Losses, l.Difference, l.Performance, l.LastWin, l.RecentResults)),
        ];
    }

    /// <summary>Pontos por jogo de uma temporada, ou de todos os jogos quando ela não é informada.</summary>
    public async Task<ChampionshipHistory> HistoryAsync(Guid id, Guid? seasonId, CancellationToken ct)
    {
        var (championship, days, lines, names) = await FinishedGamesAsync(id, seasonId, ct);
        var results = IndividualRanking.ResultsOf(days).ToLookup(r => r.PersonId);
        return new ChampionshipHistory(
            [.. days.Select(d => new HistoryGame(d.Id, d.Date))],
            [
                .. lines.Select(l => new HistoryRow(
                    names[l.PersonId], l.Points, results[l.PersonId].ToDictionary(r => r.GameDayId, r => championship.Scoring.PointsFor(r.Difference)))),
            ]);
    }

    /// <summary>Jogos encerrados e a classificação deles, com quem divide a posição em ordem alfabética.</summary>
    private async Task<(Championship Championship, IReadOnlyList<GameDay> Days, IReadOnlyList<RankingLine> Lines, IReadOnlyDictionary<Guid, PersonDto> Names)> FinishedGamesAsync(Guid id, Guid? seasonId, CancellationToken ct)
    {
        var championship = await championships.GetAsync(id, ct);
        await access.MemberAsync(championship.ClubId, ct);
        var season = seasonId is null ? null
            : championship.Seasons.FirstOrDefault(s => s.Id == seasonId) ?? throw new NotFoundException("Temporada não encontrada.");

        var days = (await gameDays.ListByChampionshipsAsync([id], ct))
            .Where(d => d.Status == GameDayStatus.Finished && (season is null || season.Contains(d.Date))).OrderBy(d => d.Date).ToList();
        var lines = IndividualRanking.Calculate(championship.Scoring, championship.RankingFor(season, clock.Today()), days);
        var names = await people.NamesAsync(lines.Select(l => l.PersonId), images, ct);
        return (championship, days, [.. lines.OrderBy(l => l.Place).ThenBy(l => names[l.PersonId].Name)], names);
    }

    /// <summary>Mudança no elenco ou nas duplas que vale também para os jogos já abertos.</summary>
    private async Task ManageRosterAsync(Guid id, Action<Championship> change, CancellationToken ct)
    {
        var championship = await championships.GetAsync(id, ct);
        await access.BoardAsync(championship.ClubId, ct);
        change(championship);
        await UpdateOpenGamesAsync(championship, ct);
        await unitOfWork.SaveAsync(ct);
    }

    private async Task UpdateOpenGamesAsync(Championship championship, CancellationToken ct)
    {
        foreach (var day in await gameDays.ListOpenAsync(championship.Id, ct))
        {
            day.FollowRoster(championship);
        }
    }

    private async Task ManageAsync(Guid id, Action<Championship> change, CancellationToken ct)
    {
        var championship = await championships.GetAsync(id, ct);
        await access.BoardAsync(championship.ClubId, ct);
        change(championship);
        await unitOfWork.SaveAsync(ct);
    }
}
