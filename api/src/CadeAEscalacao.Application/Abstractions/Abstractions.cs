using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Tournaments;

namespace CadeAEscalacao.Application.Abstractions;

/// <summary>Conta que fez a requisição.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }

    string Email { get; }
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
}

public interface IClubRepository : IRepository<Club>
{
    Task<IReadOnlyList<Club>> ListByMemberAsync(Guid personId, CancellationToken ct);

    Task<IReadOnlyList<Club>> SearchAsync(string text, CancellationToken ct);
}

public interface ISkillVoteRepository
{
    void Add(SkillVote vote);

    Task<IReadOnlyList<SkillVote>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface ITeamRepository : IRepository<Team>
{
    Task<IReadOnlyList<Team>> ListByClubAsync(Guid clubId, CancellationToken ct);
}

public interface IChampionshipRepository : IRepository<Championship>
{
    Task<IReadOnlyList<Championship>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct);
}

public interface IGameDayRepository : IRepository<GameDay>
{
    Task<IReadOnlyList<GameDay>> ListByChampionshipsAsync(IReadOnlyCollection<Guid> championshipIds, CancellationToken ct);
}

public interface IGameBallotRepository : IRepository<GameBallot>
{
    Task<IReadOnlyList<GameBallot>> ListByGamesAsync(IReadOnlyCollection<Guid> gameDayIds, CancellationToken ct);
}

public interface ITournamentRepository : IRepository<Tournament>
{
    /// <summary>Campeonatos que um dos clubes organiza, disputa ou para os quais foi convidado.</summary>
    Task<IReadOnlyList<Tournament>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct);
}

public interface IFriendlyRepository : IRepository<Friendly>
{
    /// <summary>Amistosos em que um dos clubes é mandante ou adversário.</summary>
    Task<IReadOnlyList<Friendly>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct);
}
