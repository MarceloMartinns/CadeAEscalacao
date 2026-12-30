using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Notifications;

namespace CadeAEscalacao.Application.GameDays;

public sealed record GameDaySummary(
    Guid Id, DateOnly Date, GameDayStatus Status, int? ScoreA, int? ScoreB, int? Difference, string? CoachName);

/// <param name="Person">Nulo para goleiro de aluguel ou nome não identificado na planilha.</param>
/// <param name="RecentGames">Jogos recentes, usados na ordem dos suplentes.</param>
/// <param name="Goals">Informados junto com o placar, como as assistências e os cartões. Zero também quando ninguém informou.</param>
public sealed record GameEntryDto(
    Guid Id, PersonDto? Person, PlayerKind? Kind, Side? Side, int RecentGames, IReadOnlyList<SportPosition> Positions, int? Rating,
    int Goals, int Assists, int YellowCards, int RedCards);

/// <param name="CanManageList">Colocar e tirar qualquer nome e reabrir a lista: o professor do jogo e a diretoria.</param>
public sealed record GameDayPermissions(
    bool IsBoard, bool CanManageList, bool CanSetPartner, bool CanAssignSides, bool CanChooseSide, bool CanSignUp, Guid? MyEntryId);

public sealed record GameDayDetails(
    Guid Id,
    Guid ChampionshipId,
    string ChampionshipName,
    Guid ClubId,
    DateOnly Date,
    GameDayStatus Status,
    int Capacity,
    bool AllowsDraw,
    TeamLook TeamA,
    TeamLook TeamB,
    IReadOnlyList<GameEntryDto> Playing,
    IReadOnlyList<GameEntryDto> Waiting,
    IReadOnlyList<GameEntryDto> Out,
    Guid? CoachEntryId,
    Guid? PartnerEntryId,
    int? ScoreA,
    int? ScoreB,
    int? Difference,
    GameDayPermissions Permissions);

public sealed class GameDayService(
    ClubAccess access, IChampionshipRepository championships, IGameDayRepository gameDays, IPersonRepository people, IImageStorage images, IUnitOfWork unitOfWork,
    INotificationQueue notifications, TimeProvider clock)
{
    public async Task<IReadOnlyList<GameDaySummary>> ListAsync(Guid championshipId, CancellationToken ct)
    {
        var championship = await championships.GetAsync(championshipId, ct);
        await access.MemberAsync(championship.ClubId, ct);
        var days = await gameDays.ListByChampionshipsAsync([championshipId], ct);
        Guid? CoachOf(GameDay day) => day.Entries.FirstOrDefault(e => e.Id == day.CoachEntryId)?.PersonId;
        var names = await people.NamesAsync(days.Select(CoachOf).OfType<Guid>(), images, ct);
        return
        [
            .. days.OrderByDescending(d => d.Date).Select(d => new GameDaySummary(
                d.Id, d.Date, d.Status, d.ScoreA, d.ScoreB, d.Difference, CoachOf(d) is { } id ? names[id].Name : null)),
        ];
    }

    public async Task<GameDayDetails> GetAsync(Guid id, CancellationToken ct)
    {
        var context = await LoadAsync(id, ct);
        var (day, championship, club, me) = context;
        var recent = await RecentAsync(day, championship, ct);
        var spots = day.Allocate(championship.Substitutes, recent);
        var persons = await people.ByIdAsync(day.Entries.Select(e => e.PersonId).OfType<Guid>(), ct);
        var isBoard = club.IsBoard(me);
        var myEntry = day.FindByPerson(me);

        GameEntryDto Dto(GameEntry entry)
        {
            var person = entry.PersonId is { } personId ? persons[personId] : null;
            var player = person is null ? null : club.FindMember(person.Id);
            return new GameEntryDto(
                entry.Id, person is null ? null : PersonDto.From(person, images), entry.Kind, entry.Side,
                recent.GetValueOrDefault(entry.PersonId ?? Guid.Empty), person is null ? [] : player?.PositionsOf(person, [championship.Modality]) ?? [], isBoard ? player?.Rating : null,
                entry.Goals, entry.Assists, entry.YellowCards, entry.RedCards);
        }

        return new GameDayDetails(
            day.Id, championship.Id, championship.Name, club.Id, day.Date, day.Status, day.Capacity,
            ModalityRules.For(championship.Modality).AllowsDraw, championship.TeamA, championship.TeamB,
            [.. spots.Playing.Select(Dto)], [.. spots.Waiting.Select(Dto)], [.. day.Entries.Where(e => e.IsOut).Select(Dto)],
            day.CoachEntryId, day.PartnerEntryId, day.ScoreA, day.ScoreB, day.Difference,
            new GameDayPermissions(
                isBoard,
                CanManageList: CanActAs(context, day.CoachEntryId)
                    && day.Status is GameDayStatus.ListOpen or GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice,
                CanSetPartner: CanActAs(context, day.CoachEntryId) && day.CoachEntryId is not null
                    && day.Status is GameDayStatus.ListOpen or GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice,
                CanAssignSides: CanActAs(context, day.CoachEntryId) && day.PartnerEntryId is not null
                    && day.Status is GameDayStatus.ListOpen or GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice or GameDayStatus.LineupReady,
                CanChooseSide: CanActAs(context, day.PartnerEntryId) && day.Status == GameDayStatus.WaitingPartnerChoice,
                CanSignUp: day.Status == GameDayStatus.ListOpen && myEntry is null or { IsOut: true },
                MyEntryId: myEntry is { IsOut: false } ? myEntry.Id : null));
    }

    public async Task<Guid> OpenAsync(
        Guid championshipId, DateOnly date, Guid coachId, IReadOnlyList<Guid> absentIds, CancellationToken ct)
    {
        var championship = await championships.GetAsync(championshipId, ct);
        var (club, me) = await access.BoardAsync(championship.ClubId, ct);
        await EnsureFreeDateAsync(championshipId, date, null, ct);
        var day = GameDay.Open(club, championship, date, absentIds.ToHashSet(), coachId);
        gameDays.Add(day);
        notifications.Enqueue(new Notification(
            [.. club.Members.Select(m => m.PersonId).Where(id => id != me)],
            NotificationKind.GameListOpened,
            $"Lista aberta: {championship.Name}",
            $"Jogo de {Notification.DateText(date)}. Ponha seu nome na lista.",
            $"/jogos/{day.Id}"));
        await unitOfWork.SaveAsync(ct);
        return day.Id;
    }

    public async Task RescheduleAsync(Guid id, DateOnly date, CancellationToken ct)
    {
        var context = await LoadAsync(id, ct);
        EnsureBoard(context);
        context.Day.Reschedule(context.Championship, date);
        await EnsureFreeDateAsync(context.Championship.Id, date, id, ct);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>
    /// Cada pessoa coloca o próprio nome; o professor e a diretoria colocam o de qualquer membro do clube, várias de uma vez.
    /// Os nomes entram na ordem recebida, que vale para a suplência. Se um for recusado, nenhum entra.
    /// </summary>
    /// <param name="personIds">Nulo ou vazio: a própria pessoa.</param>
    public Task SignUpAsync(Guid id, IReadOnlyList<Guid>? personIds, CancellationToken ct) => ChangeAsync(id, c =>
    {
        IReadOnlyList<Guid> names = personIds is { Count: > 0 } ? personIds : [c.Me];
        if (names.Any(personId => personId != c.Me))
        {
            EnsureManagesList(c);
        }

        foreach (var personId in names)
        {
            c.Day.SignUp(c.Club, c.Championship, personId);
        }
    }, ct);

    public Task WithdrawAsync(Guid id, Guid entryId, CancellationToken ct) => ChangeAsync(id, c =>
    {
        if (c.Day.GetEntry(entryId).PersonId != c.Me)
        {
            EnsureManagesList(c);
        }

        c.Day.Withdraw(entryId, clock.Today());
    }, ct);

    public Task AddHiredGoalkeeperAsync(Guid id, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureManagesList(c);
        c.Day.AddHiredGoalkeeper();
    }, ct);

    public async Task CloseListAsync(Guid id, CancellationToken ct)
    {
        var context = await LoadAsync(id, ct);
        EnsureBoard(context);
        context.Day.CloseList(context.Championship, await RecentAsync(context.Day, context.Championship, ct));
        await unitOfWork.SaveAsync(ct);
    }

    public Task ReopenListAsync(Guid id, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureManagesList(c);
        c.Day.ReopenList();
    }, ct);

    public Task SetCoachAsync(Guid id, Guid entryId, CancellationToken ct) =>
        AsBoardAsync(id, c => c.Day.SetCoach(c.Championship, entryId), ct);

    /// <summary>O professor do jogo e a diretoria podem trocar a dupla.</summary>
    public Task SetPartnerAsync(Guid id, Guid entryId, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureActsAs(c, c.Day.CoachEntryId, "Só o professor do jogo ou a diretoria pode trocar a dupla.");
        c.Day.SetPartnerOfTheDay(entryId);
    }, ct);

    /// <summary>
    /// Quem escala monta os times. A diretoria pode fazer por ela, porque nem todos têm conta.
    /// Com a lista ainda aberta, montar os times também a fecha.
    /// </summary>
    public async Task AssignSidesAsync(Guid id, IReadOnlyList<Guid> sideA, IReadOnlyList<Guid> sideB, CancellationToken ct)
    {
        var context = await LoadAsync(id, ct);
        var (day, championship, _, _) = context;
        EnsureActsAs(context, day.CoachEntryId, "Só quem escala ou a diretoria pode montar os times.");
        if (day.Status == GameDayStatus.ListOpen)
        {
            day.CloseList(championship, await RecentAsync(day, championship, ct));
        }

        day.AssignSides(sideA, sideB);
        await unitOfWork.SaveAsync(ct);
    }

    public Task ChooseSideAsync(Guid id, Side side, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureActsAs(c, c.Day.PartnerEntryId, "Só a dupla de quem escalou ou a diretoria pode escolher o time.");
        c.Day.ChooseSide(c.Championship, side);
    }, ct);

    /// <summary>Alguém desistiu com a escalação pronta: o professor ou a diretoria põe outra pessoa no lugar.</summary>
    public Task ReplacePlayerAsync(Guid id, Guid entryId, Guid personId, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureActsAs(c, c.Day.CoachEntryId, "Só quem escala ou a diretoria pode trocar jogadores.");
        c.Day.ReplacePlayer(c.Club, entryId, personId, clock.Today());
    }, ct);

    /// <summary>Lança o placar. Na primeira vez, avisa quem jogou que a votação abriu; correções do placar não avisam de novo.</summary>
    public async Task RegisterResultAsync(Guid id, int scoreA, int scoreB, IReadOnlyList<PlayerStats>? stats, CancellationToken ct)
    {
        var context = await LoadAsync(id, ct);
        EnsureBoard(context);
        var (day, championship) = (context.Day, context.Championship);
        var opensVoting = day.Status != GameDayStatus.Finished;
        day.RegisterResult(championship.Modality, scoreA, scoreB, stats);
        if (opensVoting)
        {
            notifications.Enqueue(new Notification(
                [.. day.Entries.Where(e => e.IsPlaying && e.PersonId is not null && e.PersonId != context.Me).Select(e => e.PersonId!.Value)],
                NotificationKind.VotingOpened,
                $"Votação aberta: {championship.Name}",
                $"Jogo de {Notification.DateText(day.Date)}: {scoreA} x {scoreB}. Vote nos craques e perebas.",
                $"/jogos/{day.Id}"));
        }

        await unitOfWork.SaveAsync(ct);
    }

    public Task CancelAsync(Guid id, CancellationToken ct) => AsBoardAsync(id, c => c.Day.Cancel(), ct);

    /// <summary>Apaga o jogo de vez, com lista, times, placar e votos. Só o presidente.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var (day, _, club, me) = await LoadAsync(id, ct);
        if (!club.IsPresident(me))
        {
            throw new ForbiddenException("Só o presidente pode excluir um jogo.");
        }

        gameDays.Remove(day);
        await unitOfWork.SaveAsync(ct);
    }

    private static bool CanActAs(Context c, Guid? entryId) =>
        c.Club.IsBoard(c.Me) || (entryId is not null && c.Day.FindByPerson(c.Me)?.Id == entryId);

    private static void EnsureActsAs(Context c, Guid? entryId, string message)
    {
        if (!CanActAs(c, entryId))
        {
            throw new ForbiddenException(message);
        }
    }

    private static void EnsureManagesList(Context c) =>
        EnsureActsAs(c, c.Day.CoachEntryId, "Só o professor do jogo ou a diretoria pode mexer nos nomes da lista.");

    private static void EnsureBoard(Context c) => EnsureActsAs(c, null, "Só o presidente e os vices podem fazer isso.");

    /// <param name="exceptId">Jogo que está mudando de data.</param>
    private async Task EnsureFreeDateAsync(Guid championshipId, DateOnly date, Guid? exceptId, CancellationToken ct)
    {
        var days = await gameDays.ListByChampionshipsAsync([championshipId], ct);
        if (days.Any(d => d.Id != exceptId && d.Date == date && d.Status != GameDayStatus.Cancelled))
        {
            throw new DomainException("Já existe um jogo nesta data.");
        }
    }

    private async Task<Context> LoadAsync(Guid id, CancellationToken ct)
    {
        var day = await gameDays.GetAsync(id, ct);
        var championship = await championships.GetAsync(day.ChampionshipId, ct);
        var (club, me) = await access.MemberAsync(championship.ClubId, ct);
        return new Context(day, championship, club, me);
    }

    private async Task<IReadOnlyDictionary<Guid, int>> RecentAsync(GameDay day, Championship championship, CancellationToken ct) =>
        IndividualRanking.RecentAppearances(
            (await gameDays.ListByChampionshipsAsync([championship.Id], ct)).Where(d => d.Date < day.Date),
            championship.Substitutes.RecentGames);

    private Task AsBoardAsync(Guid id, Action<Context> change, CancellationToken ct) => ChangeAsync(id, c =>
    {
        EnsureBoard(c);
        change(c);
    }, ct);

    private async Task ChangeAsync(Guid id, Action<Context> change, CancellationToken ct)
    {
        change(await LoadAsync(id, ct));
        await unitOfWork.SaveAsync(ct);
    }

    private sealed record Context(GameDay Day, Championship Championship, Club Club, Guid Me);
}
