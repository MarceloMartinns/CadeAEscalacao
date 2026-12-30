using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Notifications;
using CadeAEscalacao.Domain.Bets;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Records;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.Abstractions;

/// <summary>Conta que fez a requisição.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }

    string Email { get; }

    /// <summary>Administrador do sistema, definido na configuração. Só cuida das imagens denunciadas.</summary>
    bool IsAdmin { get; }
}

/// <summary>Grava tudo que mudou em uma transação.</summary>
public interface IUnitOfWork
{
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Operações comuns a todos os agregados.</summary>
public interface IRepository<T>
    where T : AggregateRoot
{
    /// <exception cref="Common.NotFoundException">Quando o id não existe.</exception>
    Task<T> GetAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<T>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);

    void Add(T aggregate);

    void Remove(T aggregate);
}

public interface IPersonRepository : IRepository<Person>
{
    Task<Person?> FindByUserAsync(Guid userId, CancellationToken ct);

    /// <summary>Até 10 pessoas com conta: pelo e-mail exato ou por parte do apelido ou do nome.</summary>
    Task<IReadOnlyList<Person>> SearchAccountsAsync(string text, CancellationToken ct);
}

public interface IClubRepository : IRepository<Club>
{
    Task<IReadOnlyList<Club>> ListByMemberAsync(Guid personId, CancellationToken ct);

    /// <summary>Clubes que convidaram a pessoa e esperam a resposta dela.</summary>
    Task<IReadOnlyList<Club>> ListInvitingAsync(Guid personId, CancellationToken ct);

    /// <summary>Clubes públicos e os da própria pessoa, pelo nome ou apelido.</summary>
    Task<IReadOnlyList<Club>> SearchAsync(string text, Guid personId, CancellationToken ct);
}

/// <summary>Guarda fora do banco os escudos (<c>clubs/{id do clube}</c>) e as fotos (<c>users/{id da conta}</c>).</summary>
public interface IImageStorage
{
    /// <summary>Endereço que o navegador usa para mostrar a imagem.</summary>
    string? UrlOf(string path);

    Task SaveAsync(string path, UploadedImage image, CancellationToken ct);

    /// <summary>Se falhar, só registra: a imagem que sobra não aparece em lugar nenhum.</summary>
    Task DeleteAsync(string path, CancellationToken ct);
}

public interface ISkillVoteRepository
{
    void Add(SkillVote vote);

    void Remove(SkillVote vote);

    Task<IReadOnlyList<SkillVote>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IChampionshipRepository : IRepository<Championship>
{
    Task<IReadOnlyList<Championship>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct);
}

public interface IGameDayRepository : IRepository<GameDay>
{
    Task<IReadOnlyList<GameDay>> ListByChampionshipsAsync(IReadOnlyCollection<Guid> championshipIds, CancellationToken ct);

    /// <summary>Jogos com a lista aberta ou ainda sem os times montados.</summary>
    Task<IReadOnlyList<GameDay>> ListOpenAsync(Guid championshipId, CancellationToken ct);
}

public interface IGameBallotRepository : IRepository<GameBallot>
{
    Task<IReadOnlyList<GameBallot>> ListByGamesAsync(IReadOnlyCollection<Guid> gameDayIds, CancellationToken ct);
}

public interface ITournamentRepository : IRepository<Tournament>
{
    /// <summary>Campeonatos internos do clube.</summary>
    Task<IReadOnlyList<Tournament>> ListInternalAsync(Guid clubId, CancellationToken ct);

    /// <summary>Campeonatos abertos em que a pessoa, ou um dos clubes, organiza, joga, pediu para entrar ou foi convidada.</summary>
    Task<IReadOnlyList<Tournament>> ListOpenOfAsync(Guid personId, IReadOnlyCollection<Guid> clubIds, CancellationToken ct);

    /// <summary>Até 50 campeonatos públicos, dos mais novos para os mais antigos, por parte do nome ou do esporte.</summary>
    Task<IReadOnlyList<Tournament>> SearchPublicAsync(string text, CancellationToken ct);

    /// <summary>Se o clube está inscrito, foi convidado ou pediu para entrar em algum campeonato aberto.</summary>
    Task<bool> HasClubAsync(Guid clubId, CancellationToken ct);
}

public interface IPushDeviceRepository : IRepository<PushDevice>
{
    Task<PushDevice?> FindByEndpointAsync(string endpoint, CancellationToken ct);

    Task<IReadOnlyList<PushDevice>> ListByPeopleAsync(IReadOnlyCollection<Guid> personIds, CancellationToken ct);
}

/// <summary>Avisos gravados, esperando o envio.</summary>
public interface IQueuedNotificationRepository : IRepository<QueuedNotification>
{
    /// <summary>
    /// Pega o próximo aviso vencido e o reserva até <paramref name="until"/>, para outra cópia da API não mandar o mesmo.
    /// Se o envio for interrompido, ele volta a valer depois disso. Nulo quando não há nenhum.
    /// </summary>
    Task<QueuedNotification?> ClaimNextAsync(DateTime now, DateTime until, CancellationToken ct);
}

public enum PushResult
{
    Sent,

    /// <summary>O aparelho não existe mais para o serviço de push: o cadastro dele pode ser apagado.</summary>
    Gone,

    Failed,
}

/// <summary>Manda um aviso a um aparelho pelo serviço de push do navegador.</summary>
public interface IPushSender
{
    /// <summary>Chave pública de envio, que o navegador usa ao aceitar os avisos. Nula sem as chaves configuradas.</summary>
    string? PublicKey { get; }

    Task<PushResult> SendAsync(PushDevice device, string payload, CancellationToken ct);
}

/// <summary>Fila dos avisos. Chame antes de gravar: o aviso entra no banco junto com a mudança, tudo ou nada, e sai em segundo plano.</summary>
public interface INotificationQueue
{
    void Enqueue(Notification notification);
}

public interface IFriendlyRepository : IRepository<Friendly>
{
    /// <summary>Amistosos que um dos clubes abriu ou em que é o adversário.</summary>
    Task<IReadOnlyList<Friendly>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct);
}

public interface ITopicRepository : IRepository<Topic>
{
    Task<IReadOnlyList<Topic>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IClubRecordRepository : IRepository<ClubRecord>
{
    Task<IReadOnlyList<ClubRecord>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IChampionshipBillingRepository : IRepository<ChampionshipBilling>
{
    Task<IReadOnlyList<ChampionshipBilling>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface ILedgerRepository : IRepository<LedgerEntry>
{
    Task<IReadOnlyList<LedgerEntry>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IExpenseSplitRepository : IRepository<ExpenseSplit>
{
    Task<IReadOnlyList<ExpenseSplit>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IWagerRepository
{
    void Add(Wager wager);

    void Remove(Wager wager);

    Task<IReadOnlyList<Wager>> ListByClubAsync(Guid clubId, CancellationToken ct);
}
