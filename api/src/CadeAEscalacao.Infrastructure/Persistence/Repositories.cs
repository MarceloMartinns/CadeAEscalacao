using CadeAEscalacao.Application.Abstractions;
using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.Moderation;
using CadeAEscalacao.Domain.Bets;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Finance;
using CadeAEscalacao.Domain.Forum;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.Moderation;
using CadeAEscalacao.Domain.Notifications;
using CadeAEscalacao.Domain.People;
using CadeAEscalacao.Domain.Records;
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

    public void Remove(SkillVote vote) => db.SkillVotes.Remove(vote);

    public async Task<IReadOnlyList<SkillVote>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await db.SkillVotes.Where(v => v.ClubId == clubId).ToListAsync(ct);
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

    public async Task<IReadOnlyList<GameDay>> ListOpenAsync(Guid championshipId, CancellationToken ct) =>
        await Set.Where(d => d.ChampionshipId == championshipId && (d.Status == GameDayStatus.ListOpen || d.Status == GameDayStatus.Drafting)).ToListAsync(ct);
}

internal sealed class GameBallotRepository(AppDbContext db) : Repository<GameBallot>(db, "Voto não encontrado."), IGameBallotRepository
{
    public async Task<IReadOnlyList<GameBallot>> ListByGamesAsync(IReadOnlyCollection<Guid> gameDayIds, CancellationToken ct) =>
        gameDayIds.Count == 0 ? [] : await Set.Where(b => gameDayIds.Contains(b.GameDayId)).ToListAsync(ct);
}

internal sealed class TournamentRepository(AppDbContext db)
    : Repository<Tournament>(db, "Campeonato não encontrado."), ITournamentRepository
{
    public async Task<IReadOnlyList<Tournament>> ListInternalAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(t => t.ClubId == clubId).ToListAsync(ct);

    public async Task<IReadOnlyList<Tournament>> ListOpenOfAsync(Guid personId, IReadOnlyCollection<Guid> clubIds, CancellationToken ct) =>
        await Set.Where(t => t.ClubId == null && (t.Organizers.Any(o => o.PersonId == personId)
            || t.Players.Any(p => p.PersonId == personId)
            || t.Entrants.Any(e => e.PersonId == personId || clubIds.Contains(e.ClubId!.Value)))).ToListAsync(ct);

    public async Task<IReadOnlyList<Tournament>> SearchPublicAsync(string text, CancellationToken ct) =>
        await Set.Where(t => t.IsPublic && (t.Name.ToLower().Contains(text.ToLower()) || (t.Sport != null && t.Sport.ToLower().Contains(text.ToLower()))))
            .OrderByDescending(t => t.Id).Take(50).ToListAsync(ct);

    public Task<bool> HasClubAsync(Guid clubId, CancellationToken ct) => Set.AnyAsync(t => t.Entrants.Any(e => e.ClubId == clubId), ct);
}

internal sealed class PushDeviceRepository(AppDbContext db) : Repository<PushDevice>(db, "Aparelho não encontrado."), IPushDeviceRepository
{
    public Task<PushDevice?> FindByEndpointAsync(string endpoint, CancellationToken ct) =>
        Set.FirstOrDefaultAsync(d => d.Endpoint == endpoint, ct);

    public async Task<IReadOnlyList<PushDevice>> ListByPeopleAsync(IReadOnlyCollection<Guid> personIds, CancellationToken ct) =>
        personIds.Count == 0 ? [] : await Set.Where(d => personIds.Contains(d.PersonId)).ToListAsync(ct);
}

internal sealed class QueuedNotificationRepository(AppDbContext db)
    : Repository<QueuedNotification>(db, "Aviso não encontrado."), IQueuedNotificationRepository
{
    public async Task<QueuedNotification?> ClaimNextAsync(DateTime now, DateTime until, CancellationToken ct)
    {
        while (await Set.Where(n => n.DueAt <= now).OrderBy(n => n.DueAt).Select(n => (Guid?)n.Id).FirstOrDefaultAsync(ct) is { } id)
        {
            // Quem consegue mudar a data fica com o aviso; se outra cópia da API chegou antes, tenta o próximo.
            var claimed = await Set.Where(n => n.Id == id && n.DueAt <= now)
                .ExecuteUpdateAsync(set => set.SetProperty(n => n.DueAt, until).SetProperty(n => n.Attempts, n => n.Attempts + 1), ct);
            if (claimed == 1)
            {
                return await GetAsync(id, ct);
            }
        }

        return null;
    }
}

internal sealed class ImageReportRepository(AppDbContext db) : Repository<ImageReport>(db, "Esta denúncia já foi resolvida."), IImageReportRepository
{
    public async Task<IReadOnlyList<ImageReport>> ListOpenAsync(IReadOnlyCollection<Guid>? personIds, CancellationToken ct)
    {
        var open = Set.Where(r => !r.IsDismissed);
        return personIds is null ? await open.ToListAsync(ct)
            : personIds.Count == 0 ? []
            : await open.Where(r => r.PersonId != null && personIds.Contains(r.PersonId.Value)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ImageReport>> ListByImageAsync(string imagePath, CancellationToken ct) =>
        await Set.Where(r => r.ImagePath == imagePath).ToListAsync(ct);
}

internal sealed class FriendlyRepository(AppDbContext db) : Repository<Friendly>(db, "Amistoso não encontrado."), IFriendlyRepository
{
    public async Task<IReadOnlyList<Friendly>> ListByClubsAsync(IReadOnlyCollection<Guid> clubIds, CancellationToken ct) =>
        clubIds.Count == 0
            ? []
            : await Set.Where(f => clubIds.Contains(f.ClubId) || clubIds.Contains(f.OpponentClubId!.Value)).ToListAsync(ct);
}

internal sealed class TopicRepository(AppDbContext db) : Repository<Topic>(db, "Tópico não encontrado."), ITopicRepository
{
    public async Task<IReadOnlyList<Topic>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(t => t.ClubId == clubId).ToListAsync(ct);
}

internal sealed class ClubRecordRepository(AppDbContext db) : Repository<ClubRecord>(db, "Recorde não encontrado."), IClubRecordRepository
{
    public async Task<IReadOnlyList<ClubRecord>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(r => r.ClubId == clubId).ToListAsync(ct);
}

internal sealed class ChampionshipBillingRepository(AppDbContext db) : Repository<ChampionshipBilling>(db, "Cobrança não encontrada."), IChampionshipBillingRepository
{
    public async Task<IReadOnlyList<ChampionshipBilling>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(x => x.ClubId == clubId).ToListAsync(ct);
}

internal sealed class LedgerRepository(AppDbContext db) : Repository<LedgerEntry>(db, "Lançamento não encontrado."), ILedgerRepository
{
    public async Task<IReadOnlyList<LedgerEntry>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(x => x.ClubId == clubId).ToListAsync(ct);
}

internal sealed class ExpenseSplitRepository(AppDbContext db) : Repository<ExpenseSplit>(db, "Rateio não encontrado."), IExpenseSplitRepository
{
    public async Task<IReadOnlyList<ExpenseSplit>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await Set.Where(x => x.ClubId == clubId).ToListAsync(ct);
}

internal sealed class WagerRepository(AppDbContext db) : IWagerRepository
{
    public void Add(Wager wager) => db.Wagers.Add(wager);

    public void Remove(Wager wager) => db.Wagers.Remove(wager);

    public async Task<IReadOnlyList<Wager>> ListByClubAsync(Guid clubId, CancellationToken ct) =>
        await db.Wagers.Where(w => w.ClubId == clubId).ToListAsync(ct);
}
