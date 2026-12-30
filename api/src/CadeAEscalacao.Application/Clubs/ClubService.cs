using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using FluentValidation;

namespace CadeAEscalacao.Application.Clubs;

public sealed record ClubRequest(
    string Name,
    string Nickname,
    IReadOnlyList<string> Colors,
    string Country,
    string? Region,
    IReadOnlyList<Modality> Modalities,
    bool IsPublic)
{
    public ClubProfile ToDomain() => new(Name, Nickname, Colors, Country, Region, Modalities, IsPublic);

    public static ClubRequest From(Club club) => new(club.Name, club.Nickname, club.Colors, club.Country, club.Region, club.Modalities, club.IsPublic);
}

public sealed class ClubRequestValidator : AbstractValidator<ClubRequest>
{
    public ClubRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().WithMessage("Informe o nome do clube.").MaximumLength(80);
        RuleFor(r => r.Nickname).NotEmpty().WithMessage("Informe o apelido do clube.").MaximumLength(40);
        RuleFor(r => r.Colors).NotEmpty().WithMessage("Escolha pelo menos uma cor.");
        RuleFor(r => r.Country).NotEmpty().WithMessage("Informe o país.");
        RuleFor(r => r.Region).MaximumLength(80);
        RuleFor(r => r.Modalities).NotEmpty().WithMessage("Escolha pelo menos uma modalidade.");
        RuleForEach(r => r.Modalities).IsInEnum();
    }
}

public sealed record ClubSummary(Guid Id, ClubRequest Profile, string? CrestUrl, int MemberCount, ClubRole? MyRole, bool HasPendingRequest);

/// <param name="Rating">Nota da diretoria. Nula para quem não é da diretoria.</param>
public sealed record ClubMemberDto(PersonDto Person, ClubRole Role, PlayerKind Kind, IReadOnlyList<SportPosition> Positions, int? Rating);

/// <param name="Positions">Só para quem não tem conta. Nulo para os outros, que escolhem as próprias no cadastro.</param>
public sealed record MemberRequest(PlayerKind Kind, IReadOnlyList<SportPosition>? Positions, int? Rating);

public sealed record JoinRequestDto(Guid Id, PersonDto Person);

public sealed record ClubInvitationDto(Guid Id, PersonDto Person);

public sealed record SkillDto(Guid Id, string Name);

/// <param name="JoinRequests">Só vem preenchido para a diretoria.</param>
/// <param name="Invitations">Convites esperando resposta. Só vem preenchido para a diretoria.</param>
/// <param name="HiddenSections">Seções que a diretoria desligou.</param>
public sealed record ClubDetails(
    Guid Id,
    ClubRequest Profile,
    ClubContact Contact,
    string? CrestUrl,
    Guid MyId,
    ClubRole MyRole,
    IReadOnlyList<ClubMemberDto> Members,
    IReadOnlyList<SkillDto> Skills,
    IReadOnlyList<JoinRequestDto> JoinRequests,
    IReadOnlyList<ClubInvitationDto> Invitations,
    IReadOnlyList<ClubSection> HiddenSections);

public sealed class ClubService(
    ClubAccess access,
    IClubRepository clubs,
    IPersonRepository people,
    IChampionshipRepository championships,
    IGameDayRepository gameDays,
    IFriendlyRepository friendlies,
    ITournamentRepository tournaments,
    ISkillVoteRepository votes,
    IClubRecordRepository records,
    IWagerRepository wagers,
    IChampionshipBillingRepository billings,
    ILedgerRepository ledger,
    IExpenseSplitRepository splits,
    IImageReportRepository imageReports,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    INotificationQueue notifications)
{
    public async Task<IReadOnlyList<ClubSummary>> ListMineAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return [.. (await clubs.ListByMemberAsync(me, ct)).Select(c => Summary(c, me)).OrderBy(c => c.Profile.Name)];
    }

    public async Task<IReadOnlyList<ClubSummary>> SearchAsync(string text, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return text.Trim().Length < 2 ? [] : [.. (await clubs.SearchAsync(text.Trim(), me, ct)).Select(c => Summary(c, me))];
    }

    public async Task<ClubDetails> GetAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var requests = club.IsBoard(me) ? club.JoinRequests : [];
        var invitations = club.IsBoard(me) ? club.Invitations : [];
        var persons = await people.ByIdAsync(
            club.Members.Select(m => m.PersonId).Concat(requests.Select(r => r.PersonId)).Concat(invitations.Select(i => i.PersonId)), ct);
        PersonDto Dto(Guid personId) => PersonDto.From(persons[personId], images);
        return new ClubDetails(
            club.Id, ClubRequest.From(club), club.ContactFor(me), CrestUrl(club), me, club.RoleOf(me)!.Value,
            [.. club.Members.Select(m => new ClubMemberDto(
                Dto(m.PersonId), m.Role, m.Kind, m.PositionsOf(persons[m.PersonId], club.Modalities), club.IsBoard(me) ? m.Rating : null)).OrderByDescending(m => m.Role).ThenBy(m => m.Person.Name)],
            [.. club.Skills.Select(s => new SkillDto(s.Id, s.Name))],
            [.. requests.Select(r => new JoinRequestDto(r.Id, Dto(r.PersonId)))],
            [.. invitations.Select(i => new ClubInvitationDto(i.Id, Dto(i.PersonId))).OrderBy(i => i.Person.Name)],
            club.HiddenSections);
    }

    public async Task<Guid> CreateAsync(ClubRequest request, CancellationToken ct)
    {
        var club = Club.Create(request.ToDomain(), await access.MyIdAsync(ct));
        clubs.Add(club);
        await unitOfWork.SaveAsync(ct);
        return club.Id;
    }

    public Task UpdateAsync(Guid clubId, ClubRequest request, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.UpdateProfile(request.ToDomain()), ct);

    public Task UpdateContactAsync(Guid clubId, ClubContact contact, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.UpdateContact(contact), ct);

    public Task SetSectionAsync(Guid clubId, ClubSection section, bool enabled, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.SetSection(section, enabled), ct);

    public async Task SetCrestAsync(Guid clubId, Stream image, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var crest = await UploadedImage.ReadAsync(image, ct);
        // Nome novo a cada envio: o navegador nunca mostra o escudo antigo guardado.
        var path = $"clubs/{club.Id}/{Guid.NewGuid():N}.{crest.Extension}";
        await images.SaveAsync(path, crest, ct);
        await ReplaceCrestAsync(club, path, ct);
    }

    public async Task RemoveCrestAsync(Guid clubId, CancellationToken ct) =>
        await ReplaceCrestAsync((await access.BoardAsync(clubId, ct)).Club, null, ct);

    /// <summary>Exclui o clube com campeonatos internos e jogos. Bloqueado se houver disputa com outros clubes.</summary>
    public async Task DeleteAsync(Guid clubId, CancellationToken ct)
    {
        var (club, _) = await access.PresidentAsync(clubId, ct);
        var sharesTournament = await tournaments.HasClubAsync(clubId, ct);
        var sharesFriendly = (await friendlies.ListByClubsAsync([clubId], ct)).Any(f => f.OpponentClubId is not null);
        if (sharesTournament || sharesFriendly)
        {
            throw new DomainException("O clube participa de campeonatos ou amistosos com outros clubes e não pode ser excluído.");
        }

        clubs.Remove(club);
        await ReplaceCrestAsync(club, null, ct);
    }

    /// <summary>Cria alguém que joga mas ainda não tem conta.</summary>
    public async Task<Guid> AddPersonWithoutAccountAsync(Guid clubId, string nickname, PlayerKind kind, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var person = Person.CreateWithoutAccount(nickname);
        people.Add(person);
        club.AddMember(person.Id);
        club.UpdateMember(person.Id, kind, [], null);
        await UpdateChampionshipsAsync(club, ct);
        await unitOfWork.SaveAsync(ct);
        return person.Id;
    }

    /// <summary>Pessoas com conta que a diretoria pode convidar: fora do clube e sem convite.</summary>
    public async Task<IReadOnlyList<PersonDto>> SearchPeopleAsync(Guid clubId, string text, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var wanted = text.Trim();
        return wanted.Length < 2 ? [] :
        [
            .. (await people.SearchAccountsAsync(wanted, ct))
                .Where(p => !club.IsMember(p.Id) && !club.IsInvited(p.Id))
                .Select(p => PersonDto.From(p, images)),
        ];
    }

    /// <summary>Convida alguém com conta. Devolve verdadeiro se a pessoa já tinha pedido para entrar e entrou na hora.</summary>
    public async Task<bool> InviteAsync(Guid clubId, Guid personId, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        if (!(await people.GetAsync(personId, ct)).HasAccount)
        {
            throw new DomainException("Só dá para convidar quem tem conta. Para os outros, adicione um jogador sem conta.");
        }

        var joined = club.Invite(personId);
        if (joined)
        {
            await UpdateChampionshipsAsync(club, ct);
        }

        else
        {
            notifications.Enqueue(new Notification(
                [personId], NotificationKind.ClubMembership, $"Convite do {club.Name}", "Você foi convidado para entrar no clube. Responda no Início.", "/"));
        }

        await unitOfWork.SaveAsync(ct);
        return joined;
    }

    public Task CancelInvitationAsync(Guid clubId, Guid invitationId, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.CancelInvitation(invitationId), ct);

    /// <summary>Quem foi convidado aceita ou recusa. Vale também para clube privado, que a pessoa ainda não vê.</summary>
    public async Task AnswerInvitationAsync(Guid clubId, bool accept, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var club = await clubs.GetAsync(clubId, ct);
        if (accept)
        {
            club.AcceptInvitation(me);
            await UpdateChampionshipsAsync(club, ct);
        }
        else
        {
            club.DeclineInvitation(me);
        }

        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>
    /// Tira do clube, das duplas e das equipes. O histórico de jogos continua, e quem voltar ao clube
    /// volta com o tipo, as posições e a nota de antes.
    /// </summary>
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
        await UpdateChampionshipsAsync(club, ct);

        foreach (var tournament in await tournaments.ListInternalAsync(clubId, ct))
        {
            tournament.RemovePlayer(personId);
        }

        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Muda o tipo, a nota e, de quem não tem conta, as posições. Vale em todos os campeonatos individuais do clube.</summary>
    public async Task UpdateMemberAsync(Guid clubId, Guid personId, MemberRequest request, CancellationToken ct)
    {
        await access.BoardAsync(clubId, ct);
        if (request.Positions is not null && (await people.GetAsync(personId, ct)).HasAccount)
        {
            throw new DomainException("Quem tem conta escolhe as próprias posições no cadastro.");
        }

        await ManagePlayersAsync(clubId, club => club.UpdateMember(personId, request.Kind, request.Positions, request.Rating), ct);
    }

    public Task SetRegularsAsync(Guid clubId, IReadOnlyCollection<Guid> personIds, CancellationToken ct) =>
        ManagePlayersAsync(clubId, club => club.SetRegulars(personIds), ct);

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

    public Task SetVicePresidentsAsync(Guid clubId, IReadOnlyCollection<Guid> personIds, CancellationToken ct) =>
        AsPresidentAsync(clubId, club => club.SetVicePresidents(personIds), ct);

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
        var club = await clubs.GetAsync(clubId, ct);
        club.RequestToJoin(me);
        notifications.Enqueue(new Notification(
            [.. club.Members.Where(m => club.IsBoard(m.PersonId)).Select(m => m.PersonId)],
            NotificationKind.ClubMembership,
            $"Pedido para entrar no {club.Name}",
            $"{(await people.GetAsync(me, ct)).DisplayName} quer entrar no clube.",
            $"/clubes/{clubId}?aba=membros"));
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
            var personId = club.GetJoinRequest(requestId).PersonId;
            club.ApproveJoinRequest(requestId);
            await UpdateChampionshipsAsync(club, ct);
        }

        await unitOfWork.SaveAsync(ct);
    }

    public Task RejectJoinRequestAsync(Guid clubId, Guid requestId, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.RejectJoinRequest(requestId), ct);

    public Task AddSkillAsync(Guid clubId, string name, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.AddSkill(name), ct);

    public Task RemoveSkillAsync(Guid clubId, Guid skillId, CancellationToken ct) =>
        AsBoardAsync(clubId, club => club.RemoveSkill(skillId), ct);

    private string? CrestUrl(Club club) => club.CrestPath is { } path ? images.UrlOf(path) : null;

    /// <summary>Grava e só depois apaga a imagem anterior: se a gravação falhar, o clube continua com ela.</summary>
    private async Task ReplaceCrestAsync(Club club, string? path, CancellationToken ct)
    {
        var previous = club.ChangeCrest(path);
        await imageReports.RemoveOfImageAsync(previous, ct);
        await unitOfWork.SaveAsync(ct);
        if (previous is not null)
        {
            await images.DeleteAsync(previous, ct);
        }
    }

    private ClubSummary Summary(Club club, Guid me) =>
        new(club.Id, ClubRequest.From(club), CrestUrl(club), club.Members.Count, club.RoleOf(me), club.JoinRequests.Any(r => r.PersonId == me));

    /// <summary>
    /// Leva o que mudou nos membros às duplas, ao rodízio e aos jogos abertos. Chame sempre que alguém entrar, sair ou mudar de tipo.
    /// </summary>
    private async Task UpdateChampionshipsAsync(Club club, CancellationToken ct)
    {
        foreach (var championship in await championships.ListByClubsAsync([club.Id], ct))
        {
            championship.FollowMembers(club);
            foreach (var day in await gameDays.ListOpenAsync(championship.Id, ct))
            {
                day.FollowMembers(club, championship);
            }
        }
    }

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

        foreach (var tournament in await tournaments.ListInternalAsync(club.Id, ct))
        {
            tournament.ReplacePerson(guestId, accountId);
        }

        foreach (var friendly in await friendlies.ListByClubsAsync([club.Id], ct))
        {
            friendly.ReplacePerson(guestId, accountId);
        }

        foreach (var vote in (await votes.ListByClubAsync(club.Id, ct)).Where(v => v.TargetId == guestId))
        {
            vote.ReplaceTarget(accountId);
        }

        foreach (var record in await records.ListByClubAsync(club.Id, ct))
        {
            record.ReplacePerson(guestId, accountId);
        }

        foreach (var wager in await wagers.ListByClubAsync(club.Id, ct))
        {
            wager.ReplacePerson(guestId, accountId);
        }

        foreach (var billing in await billings.ListByClubAsync(club.Id, ct))
        {
            billing.ReplacePerson(guestId, accountId);
        }

        foreach (var entry in (await ledger.ListByClubAsync(club.Id, ct)).Where(e => e.PersonId == guestId))
        {
            entry.ReplacePerson(accountId);
        }

        foreach (var split in await splits.ListByClubAsync(club.Id, ct))
        {
            split.ReplacePerson(guestId, accountId);
        }

        people.Remove(guest);
    }

    private async Task ManagePlayersAsync(Guid clubId, Action<Club> change, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        change(club);
        await UpdateChampionshipsAsync(club, ct);
        await unitOfWork.SaveAsync(ct);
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
