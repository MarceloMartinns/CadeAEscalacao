using System.Security.Cryptography;
using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Clubs;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.Tournaments;

public sealed record TournamentRequest(
    string Name,
    Modality Modality,
    TournamentFormat Format,
    ScoringRule? Scoring,
    DateOnly StartsOn,
    DateOnly EndsOn,
    bool DoubleRound,
    int GroupCount,
    int QualifiersPerGroup)
{
    /// <summary>Sem pontuação informada, vale a da modalidade.</summary>
    public TournamentSettings ToSettings(Modality modality) => new(
        Name, Format, Scoring ?? ModalityRules.For(modality).TeamScoring, StartsOn, EndsOn, DoubleRound, GroupCount, QualifiersPerGroup);
}

public sealed record PeriodRequest(DateOnly StartsOn, DateOnly EndsOn);

public sealed record TournamentSummary(
    Guid Id, string Name, Modality Modality, TournamentFormat Format, TournamentStatus Status, string OrganizerName, InvitationStatus MyClubStatus);

public sealed record ParticipantClub(Guid ClubId, string Name, InvitationStatus Status, bool IsMyBoard);

public sealed record StandingsTable(int? Group, IReadOnlyList<StandingLine> Lines);

public sealed record FixtureDto(
    Guid Id, bool IsKnockout, int Round, int Slot, int? Group, Guid? HomeTeamId, Guid? AwayTeamId, DateTimeOffset? PlaysAt,
    int? HomeScore, int? AwayScore, int? HomePenalties, int? AwayPenalties, Guid? WinnerId);

public sealed record TournamentDetails(
    Guid Id,
    TournamentRequest Settings,
    TournamentStatus Status,
    bool AllowsDraw,
    bool IsOrganizer,
    Guid OrganizerClubId,
    Guid? ChampionTeamId,
    IReadOnlyList<ParticipantClub> Clubs,
    IReadOnlyList<TeamDto> Teams,
    IReadOnlyList<StandingsTable> Standings,
    IReadOnlyList<FixtureDto> Fixtures);

public sealed class TournamentService(
    ClubAccess access, IClubRepository clubs, ITeamRepository teams, ITournamentRepository tournaments, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<TournamentSummary>> ListAsync(Guid clubId, CancellationToken ct)
    {
        await access.MemberAsync(clubId, ct);
        var list = await tournaments.ListByClubsAsync([clubId], ct);
        var organizers = (await clubs.ListAsync([.. list.Select(t => t.OrganizerClubId).Distinct()], ct)).ToDictionary(c => c.Id, c => c.Name);
        return
        [
            .. list.OrderByDescending(t => t.Id).Select(t => new TournamentSummary(
                t.Id, t.Name, t.Modality, t.Format, t.Status, organizers[t.OrganizerClubId],
                t.Invitations.Single(i => i.ClubId == clubId).Status)),
        ];
    }

    public async Task<TournamentDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var tournament = await tournaments.GetAsync(id, ct);
        var invited = (await clubs.ListAsync([.. tournament.Invitations.Select(i => i.ClubId)], ct)).ToDictionary(c => c.Id);
        if (!invited.Values.Any(c => c.IsMember(me)))
        {
            throw new ForbiddenException("Só membros dos clubes participantes têm acesso.");
        }

        var entered = (await teams.ListAsync([.. tournament.Teams.Select(t => t.TeamId)], ct)).OrderBy(t => t.Name);
        int?[] groups = tournament.Format switch
        {
            TournamentFormat.League => [null],
            TournamentFormat.GroupsAndKnockout when tournament.Status != TournamentStatus.Registration =>
                [.. Enumerable.Range(1, tournament.GroupCount).Select(g => (int?)g)],
            _ => [],
        };

        return new TournamentDetails(
            tournament.Id,
            new TournamentRequest(
                tournament.Name, tournament.Modality, tournament.Format, tournament.Scoring, tournament.StartsOn, tournament.EndsOn, tournament.DoubleRound,
                tournament.GroupCount, tournament.QualifiersPerGroup),
            tournament.Status,
            ModalityRules.For(tournament.Modality).AllowsDraw,
            invited[tournament.OrganizerClubId].IsBoard(me),
            tournament.OrganizerClubId,
            tournament.ChampionTeamId,
            [.. tournament.Invitations.Select(i => new ParticipantClub(i.ClubId, invited[i.ClubId].Name, i.Status, invited[i.ClubId].IsBoard(me)))],
            [.. entered.Select(t => TeamDto.From(t, invited[t.ClubId].Name) with { PlayerIds = [] })],
            [.. groups.Select(g => new StandingsTable(g, tournament.StandingsOf(g)))],
            [
                .. tournament.Fixtures.OrderBy(f => f.IsKnockout).ThenBy(f => f.Round).ThenBy(f => f.Group).ThenBy(f => f.Slot).Select(f => new FixtureDto(
                    f.Id, f.IsKnockout, f.Round, f.Slot, f.Group, f.HomeTeamId, f.AwayTeamId, f.PlaysAt,
                    f.HomeScore, f.AwayScore, f.HomePenalties, f.AwayPenalties, f.WinnerId)),
            ]);
    }

    public async Task<Guid> CreateAsync(Guid clubId, TournamentRequest request, CancellationToken ct)
    {
        (await access.BoardAsync(clubId, ct)).Club.EnsurePlays(request.Modality);
        var tournament = Tournament.Create(clubId, request.Modality, request.ToSettings(request.Modality));
        tournaments.Add(tournament);
        await unitOfWork.SaveAsync(ct);
        return tournament.Id;
    }

    public Task ConfigureAsync(Guid id, TournamentRequest request, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Configure(request.ToSettings(t.Modality)), ct);

    public Task RescheduleAsync(Guid id, PeriodRequest request, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Reschedule(request.StartsOn, request.EndsOn), ct);

    public async Task InviteAsync(Guid id, Guid clubId, CancellationToken ct)
    {
        await clubs.GetAsync(clubId, ct);
        await AsOrganizerAsync(id, t => t.Invite(clubId), ct);
    }

    public async Task AnswerInvitationAsync(Guid id, Guid clubId, bool accept, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        await access.BoardAsync(clubId, ct);
        tournament.AnswerInvitation(clubId, accept);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Cada clube inscreve as próprias equipes.</summary>
    public async Task RegisterTeamAsync(Guid id, Guid teamId, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        var team = await teams.GetAsync(teamId, ct);
        await access.BoardAsync(team.ClubId, ct);
        tournament.RegisterTeam(team);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>O próprio clube ou o organizador pode retirar a equipe.</summary>
    public async Task UnregisterTeamAsync(Guid id, Guid teamId, CancellationToken ct)
    {
        var me = await access.MyIdAsync(ct);
        var tournament = await tournaments.GetAsync(id, ct);
        var team = await teams.GetAsync(teamId, ct);
        var responsible = await clubs.ListAsync([.. new[] { team.ClubId, tournament.OrganizerClubId }.Distinct()], ct);
        if (!responsible.Any(c => c.IsBoard(me)))
        {
            throw new ForbiddenException("Só a diretoria do clube ou do organizador pode retirar a equipe.");
        }

        tournament.UnregisterTeam(teamId);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>Encerra as inscrições, sorteia a ordem das equipes e gera os jogos.</summary>
    public Task StartAsync(Guid id, CancellationToken ct) => AsOrganizerAsync(id, t =>
    {
        var order = t.Teams.Select(x => x.TeamId).ToArray();
        RandomNumberGenerator.Shuffle<Guid>(order);
        t.Start(order);
    }, ct);

    public Task StartKnockoutAsync(Guid id, CancellationToken ct) => AsOrganizerAsync(id, t => t.StartKnockout(), ct);

    public Task ScheduleAsync(Guid id, Guid fixtureId, DateTimeOffset? playsAt, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.Schedule(fixtureId, playsAt), ct);

    public Task RegisterResultAsync(Guid id, Guid fixtureId, int homeScore, int awayScore, PenaltyScore? penalties, CancellationToken ct) =>
        AsOrganizerAsync(id, t => t.RegisterResult(fixtureId, homeScore, awayScore, penalties), ct);

    private async Task AsOrganizerAsync(Guid id, Action<Tournament> change, CancellationToken ct)
    {
        var tournament = await tournaments.GetAsync(id, ct);
        await access.BoardAsync(tournament.OrganizerClubId, ct);
        change(tournament);
        await unitOfWork.SaveAsync(ct);
    }
}
