using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;

namespace CadeAEscalacao.Application.Clubs;

public sealed record TeamDto(Guid Id, Guid ClubId, string ClubName, string Name, Modality Modality, string Color, IReadOnlyList<Guid> PlayerIds)
{
    public static TeamDto From(Team team, string clubName) =>
        new(team.Id, team.ClubId, clubName, team.Name, team.Modality, team.Color, [.. team.Players.Select(p => p.PersonId)]);
}

public sealed record TeamRequest(string Name, Modality Modality, string Color, IReadOnlyList<Guid> PlayerIds);

/// <summary>Informe <see cref="OpponentTeamId"/> (equipe cadastrada) ou <see cref="OpponentName"/> (sem cadastro).</summary>
public sealed record FriendlyRequest(Guid TeamId, Guid? OpponentTeamId, string? OpponentName, DateTimeOffset PlaysAt, string? Location);

public sealed record FriendlyDto(
    Guid Id,
    TeamDto Team,
    TeamDto? OpponentTeam,
    string OpponentName,
    Modality Modality,
    DateTimeOffset PlaysAt,
    string? Location,
    FriendlyStatus Status,
    int? Score,
    int? OpponentScore,
    bool CanManage,
    bool CanAnswer);

public sealed class TeamService(
    ClubAccess access, IClubRepository clubs, ITeamRepository teams, IFriendlyRepository friendlies, IUnitOfWork unitOfWork)
{
    /// <summary>Qualquer pessoa cadastrada vê as equipes de um clube, para marcar amistosos e montar campeonatos.</summary>
    public async Task<IReadOnlyList<TeamDto>> ListAsync(Guid clubId, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var club = await clubs.GetAsync(clubId, ct);
        var list = (await teams.ListByClubAsync(clubId, ct)).OrderBy(t => t.Name).Select(t => TeamDto.From(t, club.Name));
        // Quem joga em cada equipe só interessa ao próprio clube.
        return [.. club.IsMember(me) ? list : list.Select(t => t with { PlayerIds = [] })];
    }

    public async Task<Guid> CreateAsync(Guid clubId, TeamRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var team = Team.Create(clubId, request.Name, request.Modality, request.Color);
        team.SetPlayers(club, request.PlayerIds);
        teams.Add(team);
        await unitOfWork.SaveAsync(ct);
        return team.Id;
    }

    public async Task UpdateAsync(Guid teamId, TeamRequest request, CancellationToken ct)
    {
        var team = await teams.GetAsync(teamId, ct);
        var (club, _) = await access.BoardAsync(team.ClubId, ct);
        team.Update(request.Name, request.Color);
        team.SetPlayers(club, request.PlayerIds);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task<IReadOnlyList<FriendlyDto>> ListFriendliesAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var list = await friendlies.ListByClubsAsync([clubId], ct);
        var teamById = (await teams.ListAsync(
            [.. list.SelectMany(f => new[] { f.TeamId, f.OpponentTeamId ?? f.TeamId }).Distinct()], ct)).ToDictionary(t => t.Id);
        var clubNames = (await clubs.ListAsync([.. teamById.Values.Select(t => t.ClubId).Distinct()], ct)).ToDictionary(c => c.Id, c => c.Name);

        TeamDto Dto(Guid id) => TeamDto.From(teamById[id], clubNames[teamById[id].ClubId]) with { PlayerIds = [] };
        return
        [
            .. list.OrderByDescending(f => f.PlaysAt).Select(f =>
            {
                var opponent = f.OpponentTeamId is { } id ? Dto(id) : null;
                return new FriendlyDto(
                    f.Id, Dto(f.TeamId), opponent, opponent?.Name ?? f.OpponentName!, f.Modality, f.PlaysAt, f.Location, f.Status,
                    f.Score, f.OpponentScore,
                    CanManage: f.ClubId == clubId && club.IsBoard(me),
                    CanAnswer: f.Status == FriendlyStatus.Proposed && f.OpponentClubId == clubId && club.IsBoard(me));
            }),
        ];
    }

    public async Task<Guid> CreateFriendlyAsync(FriendlyRequest request, CancellationToken ct)
    {
        var team = await teams.GetAsync(request.TeamId, ct);
        await access.BoardAsync(team.ClubId, ct);
        var friendly = request.OpponentTeamId is { } opponentId
            ? Friendly.AgainstTeam(team, await teams.GetAsync(opponentId, ct), request.PlaysAt, request.Location)
            : Friendly.AgainstUnregistered(team, request.OpponentName ?? "", request.PlaysAt, request.Location);
        friendlies.Add(friendly);
        await unitOfWork.SaveAsync(ct);
        return friendly.Id;
    }

    public async Task AnswerFriendlyAsync(Guid friendlyId, bool accept, CancellationToken ct)
    {
        var friendly = await friendlies.GetAsync(friendlyId, ct);
        await access.BoardAsync(friendly.OpponentClubId ?? friendly.ClubId, ct);
        friendly.Answer(accept);
        await unitOfWork.SaveAsync(ct);
    }

    public Task RegisterFriendlyResultAsync(Guid friendlyId, int score, int opponentScore, CancellationToken ct) =>
        ManageAsync(friendlyId, f => f.RegisterResult(score, opponentScore), ct);

    public Task CancelFriendlyAsync(Guid friendlyId, CancellationToken ct) => ManageAsync(friendlyId, f => f.Cancel(), ct);

    private async Task ManageAsync(Guid friendlyId, Action<Friendly> change, CancellationToken ct)
    {
        var friendly = await friendlies.GetAsync(friendlyId, ct);
        await access.BoardAsync(friendly.ClubId, ct);
        change(friendly);
        await unitOfWork.SaveAsync(ct);
    }
}
