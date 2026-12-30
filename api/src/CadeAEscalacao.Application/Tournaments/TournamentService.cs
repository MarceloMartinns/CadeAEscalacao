using System.Security.Cryptography;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.Tournaments;

/// <param name="Modality">Nula: outro esporte ou jogo, em <paramref name="Sport"/>. Depois de criado, não muda, como o <paramref name="Kind"/>.</param>
/// <param name="AllowsDraw">Só vale para outros esportes.</param>
public sealed record TournamentRequest(
    string Name,
    Modality? Modality,
    TournamentFormat Format,
    ScoringRule? Scoring,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool DoubleRound,
    int GroupCount,
    int QualifiersPerGroup,
    TournamentKind Kind = TournamentKind.Teams,
    string? Sport = null,
    bool AllowsDraw = true,
    bool IsPublic = false,
    string? Description = null)
{
    /// <summary>Sem pontuação informada, vale a da modalidade.</summary>
    public TournamentSettings ToSettings(Modality? modality) => new(
        Name, Format, Scoring ?? (modality is { } known ? ModalityRules.For(known).TeamScoring : ScoringRule.Default), StartsOn, EndsOn,
        DoubleRound, GroupCount, QualifiersPerGroup, Description, IsPublic, AllowsDraw);
}

public sealed record PeriodRequest(DateOnly StartsOn, DateOnly EndsOn);

/// <param name="PersonIds">Jogadores do sistema: membros, no campeonato interno; pessoas com conta, no aberto.</param>
/// <param name="GuestNames">Jogadores só pelo nome.</param>
public sealed record TeamSheetRequest(string Name, string Color, IReadOnlyList<Guid> PersonIds, IReadOnlyList<string>? GuestNames = null)
{
    public TeamSheet ToDomain() => new(Name, Color, PersonIds, GuestNames ?? []);
}

/// <summary>Quem o organizador coloca direto: uma equipe ou, no individual, o nome de alguém sem conta.</summary>
public sealed record NewEntrantRequest(TeamSheetRequest? Team = null, string? Name = null);

/// <summary>Minha inscrição. Entre clubes, <paramref name="ClubId"/> diz qual; por equipes, <paramref name="Team"/> é a minha.</summary>
public sealed record EnterRequest(Guid? ClubId = null, TeamSheetRequest? Team = null);

public sealed record InviteRequest(Guid? PersonId = null, Guid? ClubId = null);

/// <summary>O que esta pessoa é no campeonato.</summary>
public enum TournamentRole
{
    None,
    Requested,
    Invited,
    Competitor,
    Organizer,
}

public sealed record TournamentSummary(
    Guid Id, string Name, TournamentKind Kind, Modality? Modality, string? Sport, TournamentFormat Format, TournamentStatus Status, bool IsPublic,
    DateOnly StartsOn, DateOnly EndsOn, int Competitors, TournamentRole MyRole);

/// <param name="Person">Nula para quem está só pelo nome.</param>
public sealed record EntrantPlayerDto(Guid Id, string Name, PersonDto? Person);

/// <param name="ImageUrl">Foto da pessoa ou escudo do clube.</param>
/// <param name="Captain">Responsável pela equipe.</param>
/// <param name="IsMine">Eu respondo por esta inscrição: sou a pessoa, o responsável ou da diretoria do clube.</param>
public sealed record EntrantDto(
    Guid Id, EntrantStatus Status, string Name, string? Color, string? ImageUrl, PersonDto? Captain, Guid? PersonId, Guid? ClubId, int? Group, bool IsMine,
    IReadOnlyList<EntrantPlayerDto> Players);

public sealed record StandingsTable(int? Group, IReadOnlyList<StandingLine> Lines);

/// <param name="Stats">Gols, assistências e cartões dos jogadores das equipes. Pode não somar o placar: informar é opcional.</param>
public sealed record FixtureDto(
    Guid Id, bool IsKnockout, int Round, int Slot, int? Group, Guid? HomeId, Guid? AwayId, DateTimeOffset? PlaysAt,
    int? HomeScore, int? AwayScore, int? HomePenalties, int? AwayPenalties, Guid? WinnerId,
    IReadOnlyList<PlayerStats> Stats);

/// <summary>Membro que pode entrar numa equipe do campeonato interno.</summary>
/// <param name="Age">Nula para quem não tem cadastro.</param>
public sealed record TournamentCandidate(PersonDto Person, int? Age);

public sealed record TournamentClub(Guid Id, string Name);

/// <param name="Club">Clube dono do campeonato interno. Nulo no aberto.</param>
/// <param name="Entrants">Convites e pedidos só vêm para quem organiza e para o próprio interessado.</param>
/// <param name="Candidates">Só no interno, para a diretoria montar as equipes.</param>
public sealed record TournamentDetails(
    Guid Id,
    TournamentClub? Club,
    TournamentRequest Settings,
    TournamentStatus Status,
    Guid MyId,
    bool IsOrganizer,
    bool CanDelete,
    Guid? CreatorId,
    IReadOnlyList<PersonDto> Organizers,
    Guid? ChampionId,
    IReadOnlyList<EntrantDto> Entrants,
    IReadOnlyList<StandingsTable> Standings,
    IReadOnlyList<FixtureDto> Fixtures,
    IReadOnlyList<TournamentCandidate> Candidates);

/// <summary>Campeonatos com tabela: os internos de um clube e os abertos, que não são de clube nenhum.</summary>
public sealed class TournamentService(
    ClubAccess access,
    IClubRepository clubs,
    IPersonRepository people,
    ITournamentRepository tournaments,
    IImageStorage images,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    /// <summary>Campeonatos internos do clube.</summary>
    public async Task<IReadOnlyList<TournamentSummary>> ListInternalAsync(Guid clubId, CancellationToken ct)
    {
        await access.MemberAsync(clubId, ct);
        return [.. (await tournaments.ListInternalAsync(clubId, ct)).OrderByDescending(t => t.Id).Select(t => Summary(t, TournamentRole.None))];
    }

    /// <summary>Campeonatos abertos que organizo, disputo, pedi para entrar ou para os quais fui convidado.</summary>
    public async Task<IReadOnlyList<TournamentSummary>> ListMineAsync(CancellationToken ct)
    {
        var me = await ViewerAsync(ct);
        return [.. (await tournaments.ListOpenOfAsync(me.Id, me.ClubIds, ct)).OrderByDescending(t => t.Id).Select(t => Summary(t, me.RoleIn(t)))];
    }

    /// <summary>Campeonatos públicos de que ainda não participo.</summary>
    public async Task<IReadOnlyList<TournamentSummary>> SearchAsync(string? text, CancellationToken ct)
    {
        var me = await ViewerAsync(ct);
        return
        [
            .. (await tournaments.SearchPublicAsync(text?.Trim() ?? "", ct)).Where(t => me.RoleIn(t) == TournamentRole.None)
                .Select(t => Summary(t, TournamentRole.None)),
        ];
    }

    /// <summary>Pessoas com conta, para organizar, convidar ou pôr numa equipe.</summary>
    public async Task<IReadOnlyList<PersonDto>> SearchPeopleAsync(string text, CancellationToken ct)
    {
        await access.MyIdAsync(ct);
        return text.Trim().Length < 2 ? [] : [.. (await people.SearchAccountsAsync(text.Trim(), ct)).Select(p => PersonDto.From(p, images))];
    }

    public async Task<TournamentDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var (tournament, me) = await LoadAsync(id, ct);
        if (!me.CanSee(tournament))
        {
            throw new ForbiddenException(tournament.ClubId is null ? "Este campeonato é privado." : "Só membros do clube têm acesso.");
        }

        var isOrganizer = me.Organizes(tournament);
        var entrants = tournament.Entrants.Where(e => e.Status == EntrantStatus.Accepted || isOrganizer || me.AnswersFor(e)).ToList();
        var owner = tournament.ClubId is { } ownerId ? await clubs.GetAsync(ownerId, ct) : null;
        var isManagedClub = owner is not null && isOrganizer;
        var records = (await people.ListAsync(
        [
            .. entrants.Select(e => e.PersonId).Concat(tournament.Players.Select(p => p.PersonId)).OfType<Guid>()
                .Concat(tournament.Organizers.Select(o => o.PersonId)).Concat(isManagedClub ? owner!.Members.Select(m => m.PersonId) : []).Distinct(),
        ], ct)).ToDictionary(p => p.Id);
        var names = records.ToDictionary(p => p.Key, p => PersonDto.From(p.Value, images));
        var entered = (await clubs.ListAsync([.. entrants.Select(e => e.ClubId).OfType<Guid>()], ct)).ToDictionary(c => c.Id);

        EntrantDto Dto(Entrant e)
        {
            var person = e.PersonId is { } personId ? names[personId] : null;
            var club = e.ClubId is { } clubId ? entered[clubId] : null;
            var isTeam = tournament.Kind == TournamentKind.Teams;
            return new EntrantDto(
                e.Id, e.Status, e.Name ?? person?.Name ?? club!.Name, e.Color ?? club?.Colors[0],
                club is { CrestPath: { } crest } ? images.UrlOf(crest) : isTeam ? null : person?.PhotoUrl,
                isTeam ? person : null, e.PersonId, e.ClubId, e.Group, me.AnswersFor(e),
                [
                    .. tournament.PlayersOf(e.Id).Select(p => p.PersonId is { } playerId
                        ? new EntrantPlayerDto(p.Id, names[playerId].Name, names[playerId])
                        : new EntrantPlayerDto(p.Id, p.Name!, null)).OrderBy(p => p.Name),
                ]);
        }

        int?[] groups = tournament.Format switch
        {
            TournamentFormat.League => [null],
            TournamentFormat.GroupsAndKnockout when tournament.Status != TournamentStatus.Registration =>
                [.. Enumerable.Range(1, tournament.GroupCount).Select(g => (int?)g)],
            _ => [],
        };
        var today = clock.Today();
        var stats = tournament.Stats.ToLookup(s => s.FixtureId, s => new PlayerStats(s.PlayerId, s.Goals, s.Assists, s.YellowCards, s.RedCards));

        return new TournamentDetails(
            tournament.Id,
            owner is null ? null : new TournamentClub(owner.Id, owner.Name),
            new TournamentRequest(
                tournament.Name, tournament.Modality, tournament.Format, tournament.Scoring, tournament.StartsOn, tournament.EndsOn, tournament.DoubleRound,
                tournament.GroupCount, tournament.QualifiersPerGroup, tournament.Kind, tournament.Sport, tournament.AllowsDraw, tournament.IsPublic, tournament.Description),
            tournament.Status,
            me.Id,
            isOrganizer,
            owner is null ? tournament.CreatorId == me.Id : owner.PresidentId == me.Id,
            tournament.CreatorId,
            [.. tournament.Organizers.Select(o => names[o.PersonId]).OrderByDescending(p => p.Id == tournament.CreatorId).ThenBy(p => p.Name)],
            tournament.ChampionId,
            [.. entrants.Select(Dto).OrderBy(e => e.Name)],
            [.. groups.Select(g => new StandingsTable(g, tournament.StandingsOf(g)))],
            [
                .. tournament.Fixtures.OrderBy(f => f.IsKnockout).ThenBy(f => f.Round).ThenBy(f => f.Group).ThenBy(f => f.Slot).Select(f => new FixtureDto(
                    f.Id, f.IsKnockout, f.Round, f.Slot, f.Group, f.HomeId, f.AwayId, f.PlaysAt,
                    f.HomeScore, f.AwayScore, f.HomePenalties, f.AwayPenalties, f.WinnerId, [.. stats[f.Id]])),
            ],
            isManagedClub
                ? [.. owner!.Members.Select(m => new TournamentCandidate(names[m.PersonId], records[m.PersonId].AgeOn(today))).OrderBy(c => c.Person.Name)]
                : []);
    }

    public async Task<Guid> CreateInternalAsync(Guid clubId, TournamentRequest request, CancellationToken ct)
    {
        var (club, _) = await access.BoardAsync(clubId, ct);
        var modality = request.Modality ?? throw new DomainException("Escolha a modalidade.");
        return await AddAsync(Tournament.CreateInternal(club, modality, request.ToSettings(modality)), ct);
    }

    public async Task<Guid> CreateOpenAsync(TournamentRequest request, CancellationToken ct) => await AddAsync(
        Tournament.CreateOpen(await access.MyIdAsync(ct), request.Kind, request.Modality, request.Sport, request.ToSettings(request.Modality)), ct);

    public Task ConfigureAsync(Guid id, TournamentRequest request, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Configure(request.ToSettings(t.Modality)), ct);

    public Task RescheduleAsync(Guid id, PeriodRequest request, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Reschedule(request.StartsOn, request.EndsOn), ct);

    /// <summary>Só o presidente, no interno, ou quem criou, no aberto.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        if (tournament.ClubId is { } clubId)
        {
            await access.PresidentAsync(clubId, ct);
        }
        else if (tournament.CreatorId != await access.MyIdAsync(ct))
        {
            throw new ForbiddenException("Só quem criou o campeonato pode excluir.");
        }

        tournaments.Remove(tournament);
        await unitOfWork.SaveAsync(ct);
    }

    public async Task AddOrganizerAsync(Guid id, Guid personId, CancellationToken ct)
    {
        await EnsureAccountsAsync([personId], ct);
        await AsOrganizerAsync(id, t => t.AddOrganizer(personId), ct);
    }

    public Task RemoveOrganizerAsync(Guid id, Guid personId, CancellationToken ct) => AsOrganizerAsync(id, t => t.RemoveOrganizer(personId), ct);

    public async Task InviteAsync(Guid id, InviteRequest request, CancellationToken ct)
    {
        if (request.ClubId is { } clubId)
        {
            await clubs.GetAsync(clubId, ct);
            await AsOrganizerAsync(id, t => t.InviteClub(clubId), ct);
            return;
        }

        var personId = request.PersonId ?? throw new DomainException("Escolha quem convidar.");
        await EnsureAccountsAsync([personId], ct);
        await AsOrganizerAsync(id, t => t.InvitePerson(personId), ct);
    }

    /// <summary>O organizador coloca uma equipe ou um competidor sem conta.</summary>
    public async Task<Guid> AddEntrantAsync(Guid id, NewEntrantRequest request, CancellationToken ct)
    {
        var tournament = await OrganizedAsync(id, ct);
        if (request.Team is not null)
        {
            await EnsureCanPlayAsync(tournament, request.Team.PersonIds, ct);
        }

        var entrant = request.Team is not null
            ? tournament.AddTeam(request.Team.ToDomain())
            : tournament.AddCompetitor(request.Name ?? "");
        await unitOfWork.SaveAsync(ct);
        return entrant.Id;
    }

    /// <summary>Eu me inscrevo, por mim, pela minha equipe ou pelo clube que dirijo: aceita o convite ou manda um pedido.</summary>
    public async Task EnterAsync(Guid id, EnterRequest request, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        if (request.ClubId is { } clubId)
        {
            var (_, me) = await access.BoardAsync(clubId, ct);
            tournament.EnterClub(clubId, me);
        }
        else
        {
            if (request.Team is not null)
            {
                await EnsureCanPlayAsync(tournament, request.Team.PersonIds, ct);
            }

            tournament.Enter(await access.MyIdAsync(ct), request.Team?.ToDomain());
        }

        await unitOfWork.SaveAsync(ct);
    }

    public Task AcceptRequestAsync(Guid id, Guid entrantId, CancellationToken ct) => AsOrganizerAsync(id, t => t.AcceptRequest(entrantId), ct);

    public async Task UpdateTeamAsync(Guid id, Guid entrantId, TeamSheetRequest request, CancellationToken ct)
    {
        var tournament = await ForEntrantAsync(id, entrantId, ct);
        // Só confere quem está entrando: quem excluiu a conta continua na equipe, mas já não é membro nem tem conta.
        var current = tournament.PlayersOf(entrantId).Select(p => p.PersonId).ToHashSet();
        await EnsureCanPlayAsync(tournament, [.. request.PersonIds.Where(id => !current.Contains(id))], ct);
        tournament.UpdateTeam(entrantId, request.ToDomain());
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>O organizador retira, recusa ou desconvida; o próprio inscrito desiste ou recusa o convite.</summary>
    public async Task RemoveEntrantAsync(Guid id, Guid entrantId, CancellationToken ct)
    {
        (await ForEntrantAsync(id, entrantId, ct)).RemoveEntrant(entrantId);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Saio da equipe em que me puseram.</summary>
    public async Task LeaveTeamAsync(Guid id, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        tournament.RemovePlayer(await access.MyIdAsync(ct));
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Encerra as inscrições, sorteia a ordem dos participantes e gera os jogos.</summary>
    public Task StartAsync(Guid id, CancellationToken ct) => AsOrganizerAsync(id, t =>
    {
        var order = t.Competitors.Select(e => e.Id).ToArray();
        RandomNumberGenerator.Shuffle<Guid>(order);
        t.Start(order);
    }, ct);

    public Task StartKnockoutAsync(Guid id, CancellationToken ct) => AsOrganizerAsync(id, t => t.StartKnockout(), ct);

    public Task ScheduleAsync(Guid id, Guid fixtureId, DateTimeOffset? playsAt, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Schedule(fixtureId, playsAt), ct);

    public Task RegisterResultAsync(
        Guid id, Guid fixtureId, int homeScore, int awayScore, PenaltyScore? penalties, IReadOnlyList<PlayerStats>? stats, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.RegisterResult(fixtureId, homeScore, awayScore, penalties, stats), ct);

    private static TournamentSummary Summary(Tournament t, TournamentRole role) => new(
        t.Id, t.Name, t.Kind, t.Modality, t.Sport, t.Format, t.Status, t.IsPublic, t.StartsOn, t.EndsOn, t.Competitors.Count(), role);

    private async Task<Guid> AddAsync(Tournament tournament, CancellationToken ct)
    {
        tournaments.Add(tournament);
        await unitOfWork.SaveAsync(ct);
        return tournament.Id;
    }

    private async Task<Viewer> ViewerAsync(CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        return new Viewer(me, await clubs.ListByMemberAsync(me, ct));
    }

    private async Task<(Tournament Tournament, Viewer Me)> LoadAsync(Guid id, CancellationToken ct) => (await tournaments.GetAsync(id, ct), await ViewerAsync(ct));

    private async Task<Tournament> OrganizedAsync(Guid id, CancellationToken ct)
    {
        var (tournament, me) = await LoadAsync(id, ct);
        return me.Organizes(tournament)
            ? tournament
            : throw new ForbiddenException(tournament.ClubId is null ? "Só os organizadores podem fazer isso." : "Só o presidente e os vices podem fazer isso.");
    }

    private async Task<Tournament> ForEntrantAsync(Guid id, Guid entrantId, CancellationToken ct)
    {
        var (tournament, me) = await LoadAsync(id, ct);
        return me.Organizes(tournament) || me.AnswersFor(tournament.GetEntrant(entrantId))
            ? tournament
            : throw new ForbiddenException("Só o responsável e os organizadores podem fazer isso.");
    }

    private async Task AsOrganizerAsync(Guid id, Action<Tournament> change, CancellationToken ct)
    {
        change(await OrganizedAsync(id, ct));
        await unitOfWork.SaveAsync(ct);
    }

    private async Task EnsureCanPlayAsync(Tournament tournament, IReadOnlyList<Guid> personIds, CancellationToken ct)
    {
        if (tournament.ClubId is { } clubId)
        {
            var club = await clubs.GetAsync(clubId, ct);
            // Quem já estava na equipe e saiu do clube é retirado na saída, então aqui só entram membros.
            if (!personIds.All(club.IsMember))
            {
                throw new DomainException("Só membros do clube podem entrar na equipe.");
            }

            return;
        }

        await EnsureAccountsAsync(personIds, ct);
    }

    /// <summary>Quem joga sem conta pertence a um clube, e o campeonato aberto não tem ligação com os clubes.</summary>
    private async Task EnsureAccountsAsync(IReadOnlyList<Guid> personIds, CancellationToken ct)
    {
        var wanted = personIds.Distinct().ToList();
        if ((await people.ListAsync(wanted, ct)).Count(p => p.HasAccount) != wanted.Count)
        {
            throw new DomainException("Escolha só pessoas com conta. Para os outros, use o nome.");
        }
    }

    /// <summary>Quem está olhando e os clubes dela.</summary>
    private sealed record Viewer(Guid Id, IReadOnlyList<Club> Clubs)
    {
        public IReadOnlyList<Guid> ClubIds => [.. Clubs.Select(c => c.Id)];

        public bool Organizes(Tournament t) => t.ClubId is { } clubId ? IsBoard(clubId) : t.IsOrganizer(Id);

        public bool AnswersFor(Entrant e) => e.PersonId == Id || (e.ClubId is { } clubId && IsBoard(clubId));

        public bool CanSee(Tournament t) => t.ClubId is { } clubId
            ? Clubs.Any(c => c.Id == clubId)
            : t.IsPublic || RoleIn(t) != TournamentRole.None;

        public TournamentRole RoleIn(Tournament t)
        {
            if (Organizes(t))
            {
                return TournamentRole.Organizer;
            }

            if (t.Players.Any(p => p.PersonId == Id))
            {
                return TournamentRole.Competitor;
            }

            // O convite e o pedido são da diretoria; o resto do clube só passa a ver quando ele entra.
            var mine = t.Entrants.Where(e => AnswersFor(e) || (e.Status == EntrantStatus.Accepted && Clubs.Any(c => c.Id == e.ClubId))).ToList();
            return mine.Count == 0 ? TournamentRole.None : mine.Max(e => e.Status) switch
            {
                EntrantStatus.Accepted => TournamentRole.Competitor,
                EntrantStatus.Invited => TournamentRole.Invited,
                _ => TournamentRole.Requested,
            };
        }

        private bool IsBoard(Guid clubId) => Clubs.Any(c => c.Id == clubId && c.IsBoard(Id));
    }
}
