using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;

namespace CadeAEscalacao.Application.Clubs;

/// <summary>Informe <see cref="OpponentClubId"/> (clube cadastrado) ou <see cref="OpponentName"/>. Na edição, o clube não muda.</summary>
/// <param name="MaxPlayers">Vagas de cada clube. Nulo: livre.</param>
public sealed record FriendlyRequest(
    Guid? OpponentClubId, string? OpponentName, Modality Modality, DateTimeOffset PlaysAt, string? Location, int? MaxPlayers)
{
    public FriendlySettings ToSettings() => new(Modality, PlaysAt, Location, MaxPlayers);
}

/// <summary>O amistoso visto por um dos clubes: <see cref="Score"/> e as listas são dele; o adversário é o outro.</summary>
/// <param name="IsHost">O clube abriu o amistoso.</param>
/// <param name="CanAnswer">A diretoria deste clube precisa aceitar ou recusar.</param>
/// <param name="CanAttend">Eu posso pôr ou tirar o meu nome.</param>
/// <param name="CanManageList">Eu posso pôr e tirar qualquer nome.</param>
/// <param name="IsGoing">Minha resposta. Nula: ainda não respondi.</param>
public sealed record FriendlyDto(
    Guid Id,
    Guid? OpponentClubId,
    string OpponentName,
    string? OpponentCrestUrl,
    Modality Modality,
    DateTimeOffset PlaysAt,
    string? Location,
    int? MaxPlayers,
    FriendlyStatus Status,
    int? Score,
    int? OpponentScore,
    bool IsHost,
    bool CanManage,
    bool CanAnswer,
    bool CanAttend,
    bool CanManageList,
    bool? IsGoing,
    IReadOnlyList<PersonDto> Going,
    IReadOnlyList<PersonDto> Waiting,
    IReadOnlyList<PersonDto> NotGoing);

/// <summary>Amistosos dos clubes: a diretoria abre, e os membros põem o nome na lista.</summary>
public sealed class FriendlyService(
    ClubAccess access, IClubRepository clubs, IFriendlyRepository friendlies, IPersonRepository people, IImageStorage images,
    IUnitOfWork unitOfWork, TimeProvider clock)
{
    public async Task<IReadOnlyList<FriendlyDto>> ListAsync(Guid clubId, CancellationToken ct)
    {
        var (club, me) = await access.MemberAsync(clubId, ct);
        var isBoard = club.IsBoard(me);
        var list = await friendlies.ListByClubsAsync([clubId], ct);
        Guid? OpponentOf(Friendly f) => f.ClubId == clubId ? f.OpponentClubId : f.ClubId;
        var opponents = (await clubs.ListAsync([.. list.Select(OpponentOf).OfType<Guid>().Distinct()], ct)).ToDictionary(c => c.Id);
        var names = await people.NamesAsync(list.SelectMany(f => f.Entries).Where(e => e.ClubId == clubId).Select(e => e.PersonId), images, ct);

        return
        [
            .. list.OrderByDescending(f => f.PlaysAt).Select(f =>
            {
                var isHost = f.ClubId == clubId;
                var opponent = OpponentOf(f) is { } id ? opponents[id] : null;
                var (going, waiting, notGoing) = f.ListOf(clubId);
                var hasList = f.HasListFor(clubId);
                return new FriendlyDto(
                    f.Id, opponent?.Id, opponent?.Name ?? f.OpponentName!, opponent?.CrestPath is { } path ? images.UrlOf(path) : null,
                    f.Modality, f.PlaysAt, f.Location, f.MaxPlayers, f.Status,
                    isHost ? f.Score : f.OpponentScore, isHost ? f.OpponentScore : f.Score,
                    isHost,
                    CanManage: isHost && isBoard,
                    CanAnswer: !isHost && isBoard && f.Status == FriendlyStatus.Proposed,
                    CanAttend: hasList && (isBoard || !HasStarted(f)),
                    CanManageList: hasList && isBoard,
                    IsGoing: f.FindEntry(me) is { } mine && mine.ClubId == clubId ? mine.IsGoing : null,
                    [.. going.Select(p => names[p])], [.. waiting.Select(p => names[p])], [.. notGoing.Select(p => names[p])]);
            }),
        ];
    }

    public async Task<Guid> CreateAsync(Guid clubId, FriendlyRequest request, CancellationToken ct)
    {
        var (_, me) = await access.BoardAsync(clubId, ct);
        if (request.OpponentClubId is { } opponentId)
        {
            var opponent = await clubs.GetAsync(opponentId, ct);
            if (!opponent.IsPublic && !opponent.IsMember(me))
            {
                // O clube privado não aparece para quem é de fora, nem por aqui.
                throw new NotFoundException("Clube não encontrado.");
            }
        }

        var friendly = request.OpponentClubId is { } id
            ? Friendly.AgainstClub(clubId, id, request.ToSettings())
            : Friendly.AgainstUnregistered(clubId, request.OpponentName, request.ToSettings());
        friendlies.Add(friendly);
        await unitOfWork.SaveAsync(ct);
        return friendly.Id;
    }

    public Task UpdateAsync(Guid id, FriendlyRequest request, CancellationToken ct) =>
        ManageAsync(id, f => f.Update(request.OpponentName, request.ToSettings()), ct);

    public Task RegisterResultAsync(Guid id, int score, int opponentScore, CancellationToken ct) =>
        ManageAsync(id, f => f.RegisterResult(score, opponentScore), ct);

    public Task CancelAsync(Guid id, CancellationToken ct) => ManageAsync(id, f => f.Cancel(), ct);

    public async Task AnswerAsync(Guid id, bool accept, CancellationToken ct)
    {
        var friendly = await friendlies.GetAsync(id, ct);
        await access.BoardAsync(friendly.OpponentClubId ?? friendly.ClubId, ct);
        friendly.Answer(accept);
        await unitOfWork.SaveAsync(ct);
    }

    /// <summary>
    /// Cada membro responde por si, até a hora do jogo. A diretoria responde por qualquer um, até sair o placar.
    /// </summary>
    /// <param name="personIds">Nulo ou vazio: a própria pessoa.</param>
    public async Task SetAttendanceAsync(Guid clubId, Guid id, IReadOnlyList<Guid>? personIds, bool isGoing, CancellationToken ct)
    {
        var friendly = await friendlies.GetAsync(id, ct);
        var (club, me) = await access.MemberAsync(clubId, ct);
        IReadOnlyList<Guid> names = personIds is { Count: > 0 } ? personIds : [me];
        if (!club.IsBoard(me))
        {
            if (names.Any(personId => personId != me))
            {
                throw new ForbiddenException("Só o presidente e os vices podem mexer no nome dos outros.");
            }

            if (HasStarted(friendly))
            {
                throw new DomainException("O amistoso já começou: só a diretoria muda a lista.");
            }
        }

        foreach (var personId in names)
        {
            friendly.SetAttendance(club, personId, isGoing);
        }

        await unitOfWork.SaveAsync(ct);
    }

    private bool HasStarted(Friendly friendly) => friendly.PlaysAt <= clock.GetUtcNow();

    private async Task ManageAsync(Guid id, Action<Friendly> change, CancellationToken ct)
    {
        var friendly = await friendlies.GetAsync(id, ct);
        await access.BoardAsync(friendly.ClubId, ct);
        change(friendly);
        await unitOfWork.SaveAsync(ct);
    }
}
