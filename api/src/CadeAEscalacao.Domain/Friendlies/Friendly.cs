using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;

namespace CadeAEscalacao.Domain.Friendlies;

public enum FriendlyStatus
{
    /// <summary>Esperando a diretoria do clube adversário aceitar.</summary>
    Proposed,
    Scheduled,
    Declined,
    Finished,
    Cancelled,
}

/// <param name="Modality">Qualquer uma, mesmo que o clube não a pratique.</param>
/// <param name="MaxPlayers">Vagas de cada clube. Nulo: livre.</param>
public sealed record FriendlySettings(Modality Modality, DateTimeOffset PlaysAt, string? Location, int? MaxPlayers);

/// <summary>Resposta de um membro ao amistoso.</summary>
public sealed class FriendlyEntry
{
    internal FriendlyEntry(Guid clubId, Guid personId)
    {
        ClubId = clubId;
        PersonId = personId;
    }

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    /// <summary>Clube pelo qual a pessoa joga.</summary>
    public Guid ClubId { get; internal set; }

    public Guid PersonId { get; internal set; }

    public bool IsGoing { get; internal set; }

    /// <summary>Ordem de chegada, que decide as vagas.</summary>
    public int Order { get; internal set; }
}

/// <summary>Quem vai, na ordem de chegada; quem espera vaga; e quem avisou que não vai.</summary>
public sealed record FriendlyList(IReadOnlyList<Guid> Going, IReadOnlyList<Guid> Waiting, IReadOnlyList<Guid> NotGoing);

/// <summary>
/// Amistoso de um clube contra outro cadastrado, que precisa aceitar, ou contra um time sem cadastro, só com o nome.
/// Cada clube tem a sua lista de quem vai.
/// </summary>
public sealed class Friendly : AggregateRoot
{
    private readonly List<FriendlyEntry> _entries = [];

    private Friendly(Guid clubId, Guid? opponentClubId)
    {
        ClubId = clubId;
        OpponentClubId = opponentClubId;
    }

    /// <summary>Clube que abriu o amistoso.</summary>
    public Guid ClubId { get; private init; }

    public Guid? OpponentClubId { get; private init; }

    /// <summary>Nome do adversário sem cadastro.</summary>
    public string? OpponentName { get; private set; }

    public Modality Modality { get; private set; }

    public DateTimeOffset PlaysAt { get; private set; }

    public string? Location { get; private set; }

    public int? MaxPlayers { get; private set; }

    public FriendlyStatus Status { get; private set; }

    public int? Score { get; private set; }

    public int? OpponentScore { get; private set; }

    public IReadOnlyList<FriendlyEntry> Entries => _entries;

    public bool IsOpen => Status is FriendlyStatus.Proposed or FriendlyStatus.Scheduled;

    public static Friendly AgainstUnregistered(Guid clubId, string? opponentName, FriendlySettings settings)
    {
        var friendly = new Friendly(clubId, null) { Status = FriendlyStatus.Scheduled };
        friendly.Apply(opponentName, settings);
        return friendly;
    }

    public static Friendly AgainstClub(Guid clubId, Guid opponentClubId, FriendlySettings settings)
    {
        Guard.Ensure(clubId != opponentClubId, "O clube não pode jogar contra ele mesmo.");
        var friendly = new Friendly(clubId, opponentClubId) { Status = FriendlyStatus.Proposed };
        friendly.Apply(null, settings);
        return friendly;
    }

    /// <summary>
    /// Muda os dados mantendo a lista. Se o adversário cadastrado já tinha aceitado e mudou a data, o local ou a
    /// modalidade, ele precisa aceitar de novo.
    /// </summary>
    public void Update(string? opponentName, FriendlySettings settings)
    {
        Guard.Ensure(IsOpen, "Este amistoso não pode mais ser alterado.");
        var before = (Modality, PlaysAt, Location);
        Apply(opponentName, settings);
        if (OpponentClubId is not null && before != (Modality, PlaysAt, Location))
        {
            Status = FriendlyStatus.Proposed;
        }
    }

    public void Answer(bool accept)
    {
        Guard.Ensure(Status == FriendlyStatus.Proposed, "Este amistoso não está esperando resposta.");
        Status = accept ? FriendlyStatus.Scheduled : FriendlyStatus.Declined;
    }

    /// <summary>O adversário só monta a lista depois de aceitar.</summary>
    public bool HasListFor(Guid clubId) =>
        clubId == ClubId ? IsOpen : clubId == OpponentClubId && Status == FriendlyStatus.Scheduled;

    /// <summary>Põe a pessoa na lista do clube ou registra que ela não vai. Repetir a mesma resposta não muda o lugar.</summary>
    public void SetAttendance(Club club, Guid personId, bool isGoing)
    {
        Guard.Ensure(HasListFor(club.Id), "A lista deste amistoso não está aberta.");
        // Quem saiu do clube ainda pode ser tirado da lista.
        Guard.Ensure(!isGoing || club.IsMember(personId), "Só membros do clube entram na lista.");
        var entry = FindEntry(personId);
        Guard.Ensure(entry is not { IsGoing: true } || entry.ClubId == club.Id, "Esta pessoa já está na lista do outro clube.");
        if (entry is null)
        {
            entry = new FriendlyEntry(club.Id, personId);
            _entries.Add(entry);
        }
        else if (entry.ClubId == club.Id && entry.IsGoing == isGoing)
        {
            return;
        }

        entry.Order = _entries.Max(e => e.Order) + 1;
        (entry.ClubId, entry.IsGoing) = (club.Id, isGoing);
    }

    public FriendlyEntry? FindEntry(Guid personId) => _entries.Find(e => e.PersonId == personId);

    public FriendlyList ListOf(Guid clubId)
    {
        var entries = _entries.Where(e => e.ClubId == clubId).OrderBy(e => e.Order).ToList();
        Guid[] going = [.. entries.Where(e => e.IsGoing).Select(e => e.PersonId)];
        var spots = MaxPlayers ?? going.Length;
        return new([.. going.Take(spots)], [.. going.Skip(spots)], [.. entries.Where(e => !e.IsGoing).Select(e => e.PersonId)]);
    }

    public void RegisterResult(int score, int opponentScore)
    {
        Guard.Ensure(Status is FriendlyStatus.Scheduled or FriendlyStatus.Finished, "Este amistoso não pode receber resultado.");
        ModalityRules.For(Modality).EnsureScore(score, opponentScore);
        (Score, OpponentScore, Status) = (score, opponentScore, FriendlyStatus.Finished);
    }

    public void Cancel()
    {
        Guard.Ensure(IsOpen, "Este amistoso não pode ser cancelado.");
        Status = FriendlyStatus.Cancelled;
    }

    /// <summary>Troca o registro sem conta pelo da pessoa cadastrada. Se os dois responderam, vale o da pessoa cadastrada.</summary>
    public void ReplacePerson(Guid fromId, Guid toId)
    {
        if (FindEntry(fromId) is not { } entry)
        {
            return;
        }

        if (FindEntry(toId) is null)
        {
            entry.PersonId = toId;
        }
        else
        {
            _entries.Remove(entry);
        }
    }

    /// <summary>Tira da lista quem excluiu a conta. Os amistosos que já terminaram ficam como estão.</summary>
    public void Forget(Guid personId)
    {
        if (IsOpen)
        {
            _entries.RemoveAll(e => e.PersonId == personId);
        }
    }

    private void Apply(string? opponentName, FriendlySettings settings)
    {
        Guard.Ensure(Enum.IsDefined(settings.Modality), "Modalidade inválida.");
        if (settings.MaxPlayers is { } max)
        {
            Guard.InRange(max, 1, 200, "Máximo de jogadores");
        }

        OpponentName = OpponentClubId is null ? Guard.Text(opponentName, "Adversário") : null;
        Modality = settings.Modality;
        PlaysAt = settings.PlaysAt.ToUniversalTime();
        Location = string.IsNullOrWhiteSpace(settings.Location) ? null : Guard.Text(settings.Location, "Local", 200);
        MaxPlayers = settings.MaxPlayers;
    }
}
