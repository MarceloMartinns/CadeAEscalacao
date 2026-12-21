using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Tournaments;
using Microsoft.EntityFrameworkCore;

namespace CadeAEscalacao.Infrastructure.Persistence;

internal abstract class Repository<T>(AppDbContext db, string notFoundMessage) : IRepository<T>
    where T : AggregateRoot
{
    protected DbSet<T> Set { get; } = db.Set<T>();

    public async Task<T> GetAsync(Guid id, CancellationToken ct) =>
        await Set.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException(notFoundMessage);

    public async Task<IReadOnlyList<T>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? [] : await Set.Where(a => ids.Contains(a.Id)).ToListAsync(ct);

    public void Add(T aggregate) => Set.Add(aggregate);

    public void Remove(T aggregate) => Set.Remove(aggregate);
}

internal sealed class PersonRepository(AppDbContext db) : Repository<Person>(db, "Pessoa não encontrada."), IPersonRepository
{
    public Task<Person?> FindByUserAsync(Guid userId, CancellationToken ct) => Set.FirstOrDefaultAsync(p => p.UserId == userId, ct);

    public async Task<IReadOnlyList<Person>> SearchAccountsAsync(string text, CancellationToken ct)
    {
        var lower = text.ToLower();
        // O e-mail só vale inteiro, para a busca não servir de lista de e-mails.
        return await Set
            .Where(p => p.UserId != null && (p.Email!.ToLower() == lower
                || (p.Nickname != null && p.Nickname.ToLower().Contains(lower))
                || (p.FirstName + " " + p.LastName).ToLower().Contains(lower)))
            .OrderBy(p => p.Nickname ?? p.FirstName).Take(10).ToListAsync(ct);
    }
}

internal sealed class ClubRepository(AppDbContext db) : Repository<Club>(db, "Clube não encontrado."), IClubRepository
{
    public async Task<IReadOnlyList<Club>> ListByMemberAsync(Guid personId, CancellationToken ct) =>
        await Set.Where(c => c.Members.Any(m => m.PersonId == personId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Club>> ListInvitingAsync(Guid personId, CancellationToken ct) =>
        await Set.Where(c => c.Invitations.Any(i => i.PersonId == personId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Club>> SearchAsync(string text, Guid personId, CancellationToken ct) =>
        await Set
            .Where(c => c.IsPublic || c.Members.Any(m => m.PersonId == personId))
            .Where(c => c.Name.ToLower().Contains(text.ToLower()) || c.Nickname.ToLower().Contains(text.ToLower()))
            .OrderBy(c => c.Name).Take(20).ToListAsync(ct);
}

internal sealed class SkillVoteRepository(AppDbContext db) : ISkillVoteRepository
{
    public void Add(SkillVote vote) => db.SkillVotes.Add(vote);

    public async Task<IReadOnlyList<SkillVote>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await db.SkillVotes.Where(v => v.ClubId == clubId).ToListAsync(ct);
}

internal sealed class TeamRepository(AppDbContext db) : Repository<Team>(db, "Equipe não encontrada."), ITeamRepository
{
    public async Task<IReadOnlyList<Team>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(t => t.ClubId == clubId).ToListAsync(ct);
}

internal sealed class ChampionshipRepository(AppDbContext db)
    : Repository<Championship>(db, "Campeonato não encontrado."), IChampionshipRepository
{
    public async Task<IReadOnlyList<Championship>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct) =>
        clubIds.Count == 0 ? [] : await Set.Where(c => clubIds.Contains(c.ClubId)).ToListAsync(ct);
}

internal sealed class GameDayRepository(AppDbContext db) : Repository<GameDay>(db, "Jogo não encontrado."), IGameDayRepository
{
    public async Task<IReadOnlyList<GameDay>> ListByChampionshipsAsync(IReadOnlyCollection<Guid> championshipIds, CancellationToken ct) =>
        championshipIds.Count == 0 ? [] : await Set.Where(d => championshipIds.Contains(d.ChampionshipId)).ToListAsync(ct);
}

internal sealed class GameBallotRepository(AppDbContext db) : Repository<GameBallot>(db, "Voto não encontrado."), IGameBallotRepository
{
    public async Task<IReadOnlyList<GameBallot>> ListByGamesAsync(IReadOnlyCollection<Guid> gameDayIds, CancellationToken ct) =>
        gameDayIds.Count == 0 ? [] : await Set.Where(b => gameDayIds.Contains(b.GameDayId)).ToListAsync(ct);
}

internal sealed class TournamentRepository(AppDbContext db)
    : Repository<Tournament>(db, "Campeonato não encontrado."), ITournamentRepository
{
    public async Task<IReadOnlyList<Tournament>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct) =>
        clubIds.Count == 0 ? [] : await Set.Where(t => t.Invitations.Any(i => clubIds.Contains(i.ClubId))).ToListAsync(ct);
}

internal sealed class FriendlyRepository(AppDbContext db) : Repository<Friendly>(db, "Amistoso não encontrado."), IFriendlyRepository
{
    public async Task<IReadOnlyList<Friendly>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct) =>
        clubIds.Count == 0
            ? []
            : await Set.Where(f => clubIds.Contains(f.ClubId) || clubIds.Contains(f.OpponentClubId!.Value)).ToListAsync(ct);
}
