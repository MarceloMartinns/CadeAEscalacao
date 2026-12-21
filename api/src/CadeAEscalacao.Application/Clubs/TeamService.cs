using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Application.Clubs;

public sealed record TeamDto(Guid Id, Guid ClubId, string ClubName, string Name, Modality Modality, string Color, IReadOnlyList<Guid> PlayerIds)
{
    public static TeamDto From(Team team, string clubName) =>
        new(team.Id, team.ClubId, clubName, team.Name, team.Modality, team.Color, [.. team.Players.Select(p => p.PersonId)]);
}

public sealed record TeamRequest(string Name, Modality Modality, string Color, IReadOnlyList<Guid> PlayerIds);

public sealed class TeamService(
    ClubAccess access, IClubRepository clubs, ITeamRepository teams, IUnitOfWork unitOfWork)
{
    /// <summary>Qualquer pessoa cadastrada vê as equipes de um clube, para montar campeonatos.</summary>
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
        club.EnsurePlays(request.Modality);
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
}
