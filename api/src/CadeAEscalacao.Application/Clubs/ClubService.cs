using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.People;

namespace CadeAEscalacao.Application.Clubs;

public sealed record ClubSummary(Guid Id, string Name, int MemberCount, ClubRole? MyRole, bool HasPendingRequest);

public sealed record ClubMemberDto(PersonDto Person, ClubRole Role);

public sealed record JoinRequestDto(Guid Id, PersonDto Person);

public sealed record SkillDto(Guid Id, string Name);

/// <param name="JoinRequests">Só vem preenchido para a diretoria.</param>
public sealed record ClubDetails(
    Guid Id,
    string Name,
    Guid MyId,
    ClubRole MyRole,
    IReadOnlyList<ClubMemberDto> Members,
    IReadOnlyList<SkillDto> Skills,
    IReadOnlyList<JoinRequestDto> JoinRequests);

public sealed class ClubService(
    ClubAccess access,
    IClubRepository clubs,
    IPersonRepository people,
    ITeamRepository teams,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    ITournamentRepository tournaments,
    IFriendlyRepository friendlies,
    ISkillVoteRepository votes,
    IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ClubSummary>> ListMineAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return [.. (await clubs.ListByMemberAsync(me, ct)).Select(c => Summary(c, me)).OrderBy(c => c.Name)];
    }

    public async Task<IReadOnlyList<ClubSummary>> SearchAsync(string text, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return text.Trim().Length < 2 ? [] : [.. (await clubs.SearchAsync(text.Trim(), ct)).Select(c => Summary(c, me))];
    }

    public async Task<ClubDetails> GetAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var requests = club.IsBoard(me) ? club.JoinRequests : [];
        var names = await people.NamesAsync(club.Members.Select(m => m.PersonId).Concat(requests.Select(r => r.PersonId)), ct);
        return new ClubDetails(
            club.Id, club.Name, me, club.RoleOf(me)!.Value,
            [.. club.Members.Select(m => new ClubMemberDto(names[m.PersonId], m.Role)).OrderByDescending(m => m.Role).ThenBy(m => m.Person.Name)],
            [.. club.Skills.Select(s => new SkillDto(s.Id, s.Name))],
            [.. requests.Select(r => new JoinRequestDto(r.Id, names[r.PersonId]))]);
    }

    public async Task<Guid> CreateAsync(string name, CancellationToken ct)
    {
        var club = Club.Create(name, await access.MyIdAsync(ct));
        clubs.Add(club);
        await unitOfWork.SaveAsync(ct);
        return club.Id;
    }

    public Task RenameAsync(Guid clubId, string name, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.Rename(name), ct);

    /// <summary>Exclui o clube com campeonatos, jogos e equipes. Bloqueado se houver disputa com outros clubes.</summary>
    public async Task DeleteAsync(Guid clubId, CancellationToken ct)
    {
        var (club, _) = await access.PresidentAsync(clubId, ct);
        var sharesTournament = (await tournaments.ListByClubsAsync([clubId], ct)).Count > 0;
        var sharesFriendly = (await friendlies.ListByClubsAsync([clubId], ct)).Any(f => f.OpponentClubId is { } id && (id != clubId || f.ClubId != clubId));
        if (sharesTournament || sharesFriendly)
        {
            throw new DomainException("O clube tem campeonatos por equipe ou amistosos com outros clubes e não pode ser excluído.");
        }

        clubs.Remove(club);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Cria alguém que joga mas ainda não tem conta.</summary>
    public async Task<Guid> AddPersonWithoutAccountAsync(Guid clubId, string nickname, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var person = Person.CreateWithoutAccount(nickname);
        people.Add(person);
        club.AddMember(person.Id);
        await unitOfWork.SaveAsync(ct);
        return person.Id;
    }

    /// <summary>Tira do clube, dos elencos e das equipes. O histórico de jogos continua.</summary>
    public async Task RemoveMemberAsync(Guid clubId, Guid personId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        // Qualquer pessoa pode sair por conta própria. Tirar um vice mexe no poder: só o presidente.
        if (personId != me)
        {
            _ = club.RoleOf(personId) == ClubRole.VicePresident
                ? await access.PresidentAsync(clubId, ct)
                : await access.BoardAsync(clubId, ct);
        }

        club.RemoveMember(personId);
        foreach (var championship in await championships.ListByClubsAsync([clubId], ct))
        {
            if (championship.FindPlayer(personId) is not null)
            {
                championship.RemovePlayer(personId);
            }
        }

        foreach (var team in await teams.ListByClubAsync(clubId, ct))
        {
            team.RemovePlayer(personId);
        }

        await unitOfWork.SaveAsync(ct);
    }

    public Task SetVicePresidentAsync(Guid clubId, Guid personId, bool isVice, CancellationToken ct) =>
        AsPresidentAsync(clubId, club =>
        {
            if (isVice)
            {
                club.ElectVicePresident(personId);
            }
            else
            {
                club.DismissVicePresident(personId);
            }
        }, ct);

    public async Task TransferPresidencyAsync(Guid clubId, Guid personId, CancellationToken ct)
    {
        var (club, _) = await access.PresidentAsync(clubId, ct);
        if (!(await people.GetAsync(personId, ct)).HasAccount)
        {
            throw new DomainException("Só alguém com conta pode assumir a presidência.");
        }

        club.TransferPresidency(personId);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task RequestToJoinAsync(Guid clubId, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        (await clubs.GetAsync(clubId, ct)).RequestToJoin(me);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>
    /// Aprova o pedido. Com <paramref name="existingPersonId"/>, a pessoa assume o registro sem conta
    /// que já jogava no clube, com todo o histórico dele.
    /// </summary>
    public async Task ApproveJoinRequestAsync(Guid clubId, Guid requestId, Guid? existingPersonId, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        if (existingPersonId is { } guestId)
        {
            await MergeAsync(club, guestId, club.GetJoinRequest(requestId).PersonId, ct);
        }
        else
        {
            club.ApproveJoinRequest(requestId);
        }

        await unitOfWork.SaveAsync(ct);
    }

    public Task RejectJoinRequestAsync(Guid clubId, Guid requestId, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.RejectJoinRequest(requestId), ct);

    public Task AddSkillAsync(Guid clubId, string name, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.AddSkill(name), ct);

    public Task RemoveSkillAsync(Guid clubId, Guid skillId, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.RemoveSkill(skillId), ct);

    private static ClubSummary Summary(Club club, Guid me) =>
        new(club.Id, club.Name, club.Members.Count, club.RoleOf(me), club.JoinRequests.Any(r => r.PersonId == me));

    /// <summary>Registros sem conta pertencem a um só clube, então basta trocar a pessoa no que é dele.</summary>
    private async Task MergeAsync(Club club, Guid guestId, Guid accountId, CancellationToken ct)
    {
        var guest = await people.GetAsync(guestId, ct);
        if (guest.HasAccount)
        {
            throw new DomainException("Esta pessoa já tem conta; escolha um registro sem conta.");
        }

        club.ReplacePerson(guestId, accountId);
        var clubChampionships = await championships.ListByClubsAsync([club.Id], ct);
        foreach (var championship in clubChampionships)
        {
            championship.ReplacePerson(guestId, accountId);
        }

        foreach (var day in await gameDays.ListByChampionshipsAsync([.. clubChampionships.Select(c => c.Id)], ct))
        {
            day.ReplacePerson(guestId, accountId);
        }

        foreach (var team in await teams.ListByClubAsync(club.Id, ct))
        {
            team.ReplacePerson(guestId, accountId);
        }

        foreach (var vote in (await votes.ListByClubAsync(club.Id, ct)).Where(v => v.TargetId == guestId))
        {
            vote.ReplaceTarget(accountId);
        }

        people.Remove(guest);
    }

    private async Task AsBoardAsync(Guid clubId, Action<Club> change, CancellationToken ct)
    {
        change((await access.BoardAsync(clubId, ct)).Club);
        await unitOfWork.SaveAsync(ct);
    }

    private async Task AsPresidentAsync(Guid clubId, Action<Club> change, CancellationToken ct)
    {
        change((await access.PresidentAsync(clubId, ct)).Club);
        await unitOfWork.SaveAsync(ct);
    }
}
