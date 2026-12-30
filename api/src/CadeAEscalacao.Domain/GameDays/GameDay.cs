using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.GameDays;

/// <summary>
/// Um dia de jogo do campeonato individual, da lista ao resultado.
/// Fluxo: lista aberta (já com o professor e a dupla) → lista fechada → times montados por quem escala (sem ele e sem a dupla) →
/// a dupla escolhe o lado → escalação pronta, ainda editável → resultado.
/// </summary>
public sealed class GameDay : AggregateRoot
{
    private readonly List<GameEntry> _entries = [];

    private GameDay(Guid championshipId, DateOnly date, int capacity)
    {
        ChampionshipId = championshipId;
        Date = date;
        Capacity = capacity;
    }

    public Guid ChampionshipId { get; private init; }

    public DateOnly Date { get; private set; }

    public int Capacity { get; private init; }

    public GameDayStatus Status { get; private set; }

    public IReadOnlyList<GameEntry> Entries => _entries;

    /// <summary>Inscrição de quem escala, o professor do jogo.</summary>
    public Guid? CoachEntryId { get; private set; }

    /// <summary>Inscrição da dupla de quem escala (a de sempre ou a do dia).</summary>
    public Guid? PartnerEntryId { get; private set; }

    public int? ScoreA { get; private set; }

    public int? ScoreB { get; private set; }

    /// <summary>
    /// Saldo do time A. Fica separado do placar porque os jogos importados das planilhas podem ter só o saldo.
    /// </summary>
    public int? Difference { get; private set; }

    private int NextOrder => _entries.Count == 0 ? 1 : _entries.Max(e => e.Order) + 1;

    /// <summary>
    /// Abre a lista com todos os mensalistas, menos quem já avisou que não vai, e indica o professor.
    /// A dupla dele entra sozinha se for jogar.
    /// </summary>
    public static GameDay Open(Club club, Championship championship, DateOnly date, IReadOnlySet<Guid> absentIds, Guid coachId)
    {
        EnsureInSeason(championship, date);
        var day = new GameDay(championship.Id, date, championship.Capacity);
        foreach (var player in club.Members.Where(m => m.Kind == PlayerKind.Regular))
        {
            var isOut = absentIds.Contains(player.PersonId);
            day._entries.Add(new GameEntry(player.PersonId, player.Kind, day.NextOrder) { HasReservedSpot = !isOut, IsOut = isOut });
        }

        var coach = day.FindByPerson(coachId);
        Guard.Ensure(coach is { IsOut: false }, "O professor precisa ser um mensalista que vai jogar.");
        day.SetCoach(championship, coach!.Id);
        return day;
    }

    /// <summary>Cria um jogo já encerrado, vindo das planilhas antigas.</summary>
    public static GameDay Import(
        Championship championship, DateOnly date, IEnumerable<ImportedPlayer> players, Guid? coachId, int difference, (int A, int B)? score)
    {
        var day = new GameDay(championship.Id, date, championship.Capacity) { Status = GameDayStatus.Finished };
        foreach (var player in players)
        {
            Guard.Ensure(
                player.PersonId is not { } id || day.FindByPerson(id) is null, $"Pessoa repetida no jogo de {date:dd/MM/yyyy}.");
            day._entries.Add(new GameEntry(player.PersonId, player.Kind, day.NextOrder) { IsPlaying = true, Side = player.Side });
        }

        day.CoachEntryId = coachId is { } coach ? day.FindByPerson(coach)?.Id : null;
        day.Difference = difference;
        if (score is { } s)
        {
            Guard.Ensure(s.A - s.B == difference, $"Placar e saldo não combinam no jogo de {date:dd/MM/yyyy}.");
            (day.ScoreA, day.ScoreB) = s;
        }

        return day;
    }

    /// <summary>
    /// Leva ao jogo que já está aberto o que mudou nos membros do clube depois: o mensalista novo ou que voltou entra na lista,
    /// e a dupla formada agora vale para o professor que ainda não tem uma. Quem avisou que não vai continua fora.
    /// </summary>
    public void FollowMembers(Club club, Championship championship)
    {
        if (Status == GameDayStatus.ListOpen)
        {
            foreach (var player in club.Members.Where(m => m.Kind == PlayerKind.Regular && FindByPerson(m.PersonId) is null))
            {
                SignUp(club, championship, player.PersonId);
            }
        }

        if (Status is GameDayStatus.ListOpen or GameDayStatus.Drafting)
        {
            PartnerEntryId ??= UsualPartner(championship)?.Id;
        }
    }

    /// <summary>Muda a data, com o resto do jogo como está. Vale também para corrigir a de um jogo encerrado.</summary>
    public void Reschedule(Championship championship, DateOnly date)
    {
        Guard.Ensure(Status != GameDayStatus.Cancelled, "Este jogo foi cancelado. Abra outra lista na data nova.");
        EnsureInSeason(championship, date);
        Date = date;
    }

    /// <summary>Coloca o nome na lista. Mensalista que tinha saído volta disputando vaga, sem lugar garantido.</summary>
    public void SignUp(Club club, Championship championship, Guid personId)
    {
        EnsureListOpen();
        var player = club.GetMember(personId);

        if (FindByPerson(personId) is not { } entry)
        {
            _entries.Add(new GameEntry(personId, player.Kind, NextOrder) { HasReservedSpot = player.Kind == PlayerKind.Regular });
        }
        else
        {
            Guard.Ensure(entry.IsOut, "Este nome já está na lista.");
            entry.Order = NextOrder;
            (entry.IsOut, entry.LeftOn) = (false, null);
        }

        PartnerEntryId ??= UsualPartner(championship)?.Id;
    }

    public void Withdraw(Guid entryId, DateOnly today)
    {
        EnsureListOpen();
        var entry = GetEntry(entryId);
        Guard.Ensure(!entry.IsOut, "Este nome já saiu da lista.");

        if (entry.PersonId is null)
        {
            _entries.Remove(entry);
            return;
        }

        (entry.IsOut, entry.LeftOn) = (true, today);
        entry.HasReservedSpot = false;
        if (entryId == CoachEntryId)
        {
            (CoachEntryId, PartnerEntryId) = (null, null);
        }
        else if (entryId == PartnerEntryId)
        {
            PartnerEntryId = null;
        }
    }

    /// <summary>Tira da lista aberta quem excluiu a conta. Depois que a lista fecha, o jogo fica como está.</summary>
    public void Forget(Guid personId)
    {
        if (Status != GameDayStatus.ListOpen || FindByPerson(personId) is not { } entry)
        {
            return;
        }

        if (entry.Id == CoachEntryId)
        {
            (CoachEntryId, PartnerEntryId) = (null, null);
        }
        else if (entry.Id == PartnerEntryId)
        {
            PartnerEntryId = null;
        }

        _entries.Remove(entry);
    }

    public void AddHiredGoalkeeper()
    {
        EnsureListOpen();
        Guard.Ensure(_entries.Count(e => e.PersonId is null) < 2, "Já há dois goleiros de aluguel.");
        _entries.Add(new GameEntry(null, null, NextOrder) { HasReservedSpot = true });
    }

    /// <summary>Distribui as vagas conforme a regra de suplentes do campeonato.</summary>
    /// <param name="recentAppearances">Jogos recentes por pessoa; quem não aparece tem zero.</param>
    public SpotAllocation Allocate(SubstitutePolicy policy, IReadOnlyDictionary<Guid, int> recentAppearances)
    {
        if (Status != GameDayStatus.ListOpen)
        {
            return new SpotAllocation(
                Capacity,
                [.. _entries.Where(e => e.IsPlaying).OrderBy(e => e.Order)],
                [.. _entries.Where(e => !e.IsPlaying && !e.IsOut).OrderBy(e => e.Order)]);
        }

        // Goleiro de aluguel e mensalista têm vaga; os demais disputam o que sobrou.
        var queue = _entries
            .Where(e => !e.IsOut)
            .OrderByDescending(e => e.HasReservedSpot)
            .ThenBy(e => policy.FixedFirst && e.Kind == PlayerKind.OccasionalSubstitute)
            .ThenByDescending(e => policy.Order == SubstituteOrder.RecentAppearances && e is { HasReservedSpot: false, PersonId: { } id }
                ? recentAppearances.GetValueOrDefault(id)
                : 0)
            .ThenBy(e => e.Order)
            .ToList();

        return new SpotAllocation(Capacity, [.. queue.Take(Capacity)], [.. queue.Skip(Capacity)]);
    }

    /// <summary>Fecha a lista. Se o professor ficou de fora, o rodízio indica outro; se foi a dupla, vale a de sempre.</summary>
    public void CloseList(Championship championship, IReadOnlyDictionary<Guid, int> recentAppearances)
    {
        EnsureListOpen();
        var playing = Allocate(championship.Substitutes, recentAppearances).Playing;
        Guard.Ensure(playing.Count >= 4, "São necessários pelo menos 4 jogadores para escalar.");

        foreach (var entry in playing)
        {
            entry.IsPlaying = true;
        }

        Status = GameDayStatus.Drafting;
        if (CoachEntryId is { } current && GetEntry(current).IsPlaying)
        {
            if (PartnerEntryId is not { } partner || !GetEntry(partner).IsPlaying)
            {
                PartnerEntryId = UsualPartner(championship)?.Id;
            }

            return;
        }

        (CoachEntryId, PartnerEntryId) = (null, null);
        var present = playing.Where(e => e.PersonId is not null && e.Kind == PlayerKind.Regular).Select(e => e.PersonId!.Value).ToHashSet();
        if (championship.NextCoach(present) is { } coachId)
        {
            SetCoach(championship, FindByPerson(coachId)!.Id);
        }
    }

    public void ReopenList()
    {
        EnsureDrafting();
        ClearSides();
        _entries.ForEach(e => e.IsPlaying = false);
        Status = GameDayStatus.ListOpen;
    }

    /// <summary>A diretoria pode trocar o professor. A dupla é refeita e os times recomeçam.</summary>
    public void SetCoach(Championship championship, Guid entryId)
    {
        EnsureLineupNotReady();
        var coach = GetPresentPerson(entryId);
        Guard.Ensure(coach.Kind == PlayerKind.Regular, "Só mensalistas escalam.");

        CoachEntryId = coach.Id;
        PartnerEntryId = UsualPartner(championship)?.Id;
        RestartDraft();
    }

    /// <summary>Dupla do dia, no lugar da de sempre ou quando ela não existe ou não vai jogar.</summary>
    public void SetPartnerOfTheDay(Guid entryId)
    {
        EnsureLineupNotReady();
        Guard.Ensure(CoachEntryId is not null, "Defina antes quem escala.");
        Guard.Ensure(entryId != CoachEntryId, "Quem escala não pode ser a própria dupla.");
        PartnerEntryId = GetPresentPerson(entryId).Id;
        RestartDraft();
    }

    /// <summary>
    /// Quem escala divide todos, menos ele e a dupla. Até a dupla escolher, refazer recomeça a escolha.
    /// Com a escalação pronta, só os outros mudam de time: o professor e a dupla continuam onde estão.
    /// </summary>
    public void AssignSides(IReadOnlyCollection<Guid> sideA, IReadOnlyCollection<Guid> sideB)
    {
        var isReady = Status == GameDayStatus.LineupReady;
        Guard.Ensure(
            isReady || Status is GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice, "A escalação não pode ser mudada agora.");
        Guard.Ensure(CoachEntryId is not null && PartnerEntryId is not null, "Defina antes quem escala e a dupla.");

        var expected = _entries
            .Where(e => e.IsPlaying && e.Id != CoachEntryId && e.Id != PartnerEntryId).Select(e => e.Id).ToHashSet();
        Guard.Ensure(
            sideA.Count + sideB.Count == expected.Count && expected.SetEquals(sideA.Concat(sideB)),
            "Cada jogador precisa estar em um time, menos quem escala e a dupla.");

        // Professor e dupla trocados depois da escalação deixam o lugar deles entre os outros, então contam os times inteiros.
        int Total(IReadOnlyCollection<Guid> chosen, Side side) =>
            chosen.Count + _entries.Count(e => e.IsPlaying && !expected.Contains(e.Id) && e.Side == side);
        Guard.Ensure(Math.Abs(Total(sideA, Side.A) - Total(sideB, Side.B)) <= 1, "Os times podem ter no máximo um jogador de diferença.");

        foreach (var entry in _entries.Where(e => expected.Contains(e.Id)))
        {
            entry.Side = sideA.Contains(entry.Id) ? Side.A : Side.B;
        }

        if (!isReady)
        {
            Status = GameDayStatus.WaitingPartnerChoice;
        }
    }

    /// <summary>A dupla escolhe o lado; quem escalou vai para o outro e passa para o fim do rodízio.</summary>
    public void ChooseSide(Championship championship, Side side)
    {
        Guard.Ensure(Status == GameDayStatus.WaitingPartnerChoice, "Os times ainda não foram montados.");
        var coach = GetEntry(CoachEntryId!.Value);
        GetEntry(PartnerEntryId!.Value).Side = side;
        coach.Side = side == Side.A ? Side.B : Side.A;
        Status = GameDayStatus.LineupReady;
        championship.CompleteCoachTurn(coach.PersonId!.Value);
    }

    /// <summary>Alguém desistiu depois da escalação: outro membro do clube assume o lugar no mesmo time.</summary>
    public void ReplacePlayer(Club club, Guid leavingEntryId, Guid personId, DateOnly today)
    {
        Guard.Ensure(Status == GameDayStatus.LineupReady, "Só é possível trocar jogadores com a escalação pronta.");
        var leaving = GetEntry(leavingEntryId);
        Guard.Ensure(leaving.IsPlaying, "Esta pessoa não está escalada.");

        var arriving = FindByPerson(personId);
        Guard.Ensure(arriving is not { IsPlaying: true }, "Esta pessoa já está escalada.");
        if (arriving is null)
        {
            arriving = new GameEntry(personId, club.GetMember(personId).Kind, NextOrder);
            _entries.Add(arriving);
        }

        (arriving.IsOut, arriving.LeftOn, arriving.IsPlaying, arriving.Side) = (false, null, true, leaving.Side);
        (leaving.IsOut, leaving.LeftOn, leaving.IsPlaying, leaving.Side) = (true, today, false, null);
    }

    /// <summary>Registra ou corrige o placar.</summary>
    /// <param name="stats">Gols, assistências e cartões, pelo nome na lista. Opcional; substitui o que havia antes.</param>
    public void RegisterResult(Modality modality, int scoreA, int scoreB, IReadOnlyCollection<PlayerStats>? stats = null)
    {
        Guard.Ensure(Status is GameDayStatus.LineupReady or GameDayStatus.Finished, "A escalação ainda não está pronta.");
        ModalityRules.For(modality).EnsureScore(scoreA, scoreB);

        var byPlayer = PlayerStats.Read(modality, stats);
        Guard.Ensure(byPlayer.Keys.All(id => GetEntry(id).IsPlaying), "Só quem jogou pode ter gols, assistências ou cartões.");
        PlayerStats.EnsureFit(byPlayer.Values.Where(s => GetEntry(s.PlayerId).Side == Side.A), scoreA);
        PlayerStats.EnsureFit(byPlayer.Values.Where(s => GetEntry(s.PlayerId).Side == Side.B), scoreB);

        _entries.ForEach(e => e.SetStats(byPlayer.GetValueOrDefault(e.Id)));
        (ScoreA, ScoreB, Difference, Status) = (scoreA, scoreB, scoreA - scoreB, GameDayStatus.Finished);
    }

    public void Cancel()
    {
        Guard.Ensure(Status is not (GameDayStatus.Finished or GameDayStatus.Cancelled), "Este jogo não pode ser cancelado.");
        Status = GameDayStatus.Cancelled;
    }

    /// <summary>Saldo do ponto de vista de um dos lados.</summary>
    public int DifferenceFor(Side side) => (side == Side.A ? 1 : -1) * (Difference ?? 0);

    public GameEntry? FindByPerson(Guid personId) => _entries.Find(e => e.PersonId == personId);

    public GameEntry GetEntry(Guid entryId) =>
        _entries.Find(e => e.Id == entryId) ?? throw new DomainException("Nome não encontrado na lista.");

    /// <summary>Troca o registro sem conta pelo da pessoa cadastrada.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (FindByPerson(fromId) is not { } entry)
        {
            return;
        }

        Guard.Ensure(FindByPerson(toId) is null, $"As duas pessoas estão na lista do jogo de {Date:dd/MM/yyyy}.");
        entry.PersonId = toId;
    }

    private static void EnsureInSeason(Championship championship, DateOnly date) => Guard.Ensure(
        championship.Seasons.Any(s => s.Contains(date)), $"O dia {date:dd/MM/yyyy} está fora das temporadas deste campeonato.");

    /// <summary>Com a lista aberta, quem está nela; depois, quem ficou com vaga.</summary>
    private bool IsPresent(GameEntry entry) => Status == GameDayStatus.ListOpen ? !entry.IsOut : entry.IsPlaying;

    /// <summary>A dupla de sempre do professor, se ela estiver no jogo.</summary>
    private GameEntry? UsualPartner(Championship championship) =>
        CoachEntryId is { } coachId && championship.PartnerOf(GetEntry(coachId).PersonId!.Value) is { } partnerId
        && FindByPerson(partnerId) is { } partner && IsPresent(partner) ? partner : null;

    private GameEntry GetPresentPerson(Guid entryId)
    {
        var entry = GetEntry(entryId);
        Guard.Ensure(
            entry.PersonId is not null && IsPresent(entry), "Escolha alguém que vai jogar (goleiro de aluguel não vale).");
        return entry;
    }

    private void RestartDraft()
    {
        ClearSides();
        if (Status == GameDayStatus.WaitingPartnerChoice)
        {
            Status = GameDayStatus.Drafting;
        }
    }

    private void ClearSides() => _entries.ForEach(e => e.Side = null);

    private void EnsureListOpen() => Guard.Ensure(Status == GameDayStatus.ListOpen, "A lista não está aberta.");

    private void EnsureLineupNotReady() => Guard.Ensure(
        Status is GameDayStatus.ListOpen or GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice,
        "O professor e a dupla não podem ser mudados agora.");

    private void EnsureDrafting() => Guard.Ensure(
        Status is GameDayStatus.Drafting or GameDayStatus.WaitingPartnerChoice, "A escalação não pode ser mudada agora.");
}
