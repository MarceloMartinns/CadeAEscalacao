using CadeAEscalacao.Application.Common;
using CadeAEscalacao.Application.People;
using Microsoft.EntityFrameworkCore;

namespace CadeAEscalacao.Infrastructure.Persistence;

internal sealed class PersonalDataRepository(AppDbContext db) : IPersonalDataRepository
{
    public async Task<PersonalData> LoadAsync(Guid personId, CancellationToken ct)
    {
        var clubs = await db.Clubs.Where(c => c.Members.Any(m => m.PersonId == personId)
            || c.FormerMembers.Any(m => m.PersonId == personId)
            || c.JoinRequests.Any(r => r.PersonId == personId)
            || c.Invitations.Any(i => i.PersonId == personId)).ToListAsync(ct);
        var gameDays = await db.GameDays.Where(d => d.Entries.Any(e => e.PersonId == personId)).ToListAsync(ct);
        var clubIds = clubs.Select(c => c.Id).ToList();
        var championshipIds = gameDays.Select(d => d.ChampionshipId).Distinct().ToList();
        var entryIds = gameDays.Select(d => d.FindByPerson(personId)!.Id).ToList();

        return new(
            clubs,
            await db.Championships.Where(c => clubIds.Contains(c.ClubId) || championshipIds.Contains(c.Id)).ToListAsync(ct),
            gameDays,
            await db.GameBallots.Where(b => entryIds.Contains(b.VoterEntryId)).ToListAsync(ct),
            await db.Friendlies.Where(f => f.Entries.Any(e => e.PersonId == personId)).ToListAsync(ct),
            await db.Tournaments.Where(t => t.CreatorId == personId
                || t.Organizers.Any(o => o.PersonId == personId)
                || t.Entrants.Any(e => e.PersonId == personId)
                || t.Players.Any(p => p.PersonId == personId)).ToListAsync(ct),
            await db.Topics.Where(t => t.AuthorId == personId
                || t.Comments.Any(c => c.AuthorId == personId)
                || t.Votes.Any(v => v.PersonId == personId)
                || t.Likes.Any(l => l.PersonId == personId)).ToListAsync(ct),
            await db.LedgerEntries.Where(e => e.PersonId == personId).ToListAsync(ct),
            await db.ExpenseSplits.Where(s => s.Shares.Any(x => x.PersonId == personId)).ToListAsync(ct),
            await db.SkillVotes.Where(v => v.VoterId == personId).ToListAsync(ct),
            await db.SkillVotes.Where(v => v.TargetId == personId).ToListAsync(ct),
            await db.Wagers.Where(w => w.PersonId == personId).ToListAsync(ct),
            await db.ClubRecords.Where(r => r.Marks.Any(m => m.PersonId == personId)).ToListAsync(ct),
            await db.PushDevices.Where(d => d.PersonId == personId).ToListAsync(ct),
            await db.ImageReports.Where(r => r.ReporterId == personId).ToListAsync(ct));
    }

    public async Task<AccountInfo> GetAccountAsync(Guid userId, CancellationToken ct)
    {
        var user = await FindAsync(userId, ct);
        return new(
            user.Email!, user.PasswordHash is not null, await db.UserLogins.AnyAsync(l => l.UserId == userId, ct),
            user.PrivacyAcceptedAt, user.PrivacyVersion);
    }

    public async Task RemoveAccountAsync(Guid userId, CancellationToken ct) => db.Users.Remove(await FindAsync(userId, ct));

    /// <summary>A sessão de outro aparelho pode durar alguns minutos depois de a conta ser excluída.</summary>
    private async Task<AppUser> FindAsync(Guid userId, CancellationToken ct) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException("Esta conta não existe mais.");
}
