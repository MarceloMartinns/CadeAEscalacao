using CadeAEscalacao.Application.Abstractions;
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
using CadeAEscalacao.Infrastructure.Notifications;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace CadeAEscalacao.Infrastructure.Persistence;

/// <summary>Conta de login. Os dados da pessoa ficam em <see cref="Person"/>.</summary>
public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Quando aceitou a política de privacidade. Nulo nas contas de antes de ela existir.</summary>
    public DateTimeOffset? PrivacyAcceptedAt { get; set; }

    /// <summary>Versão da política que estava no ar quando a pessoa aceitou.</summary>
    public string? PrivacyVersion { get; set; }
}

/// <param name="signal">Acorda o envio de avisos. Nulo nas ferramentas do EF.</param>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, NotificationSignal? signal = null)
    : IdentityUserContext<AppUser, Guid>(options), IUnitOfWork
{
    /// <summary>Fora do schema <c>public</c>, que o Supabase publica na API de dados dele.</summary>
    public const string Schema = "app";

    public DbSet<Person> People => Set<Person>();

    public DbSet<Club> Clubs => Set<Club>();

    public DbSet<SkillVote> SkillVotes => Set<SkillVote>();

    public DbSet<Championship> Championships => Set<Championship>();

    public DbSet<GameDay> GameDays => Set<GameDay>();

    public DbSet<GameBallot> GameBallots => Set<GameBallot>();

    public DbSet<Tournament> Tournaments => Set<Tournament>();

    public DbSet<Friendly> Friendlies => Set<Friendly>();

    public DbSet<PushDevice> PushDevices => Set<PushDevice>();

    public DbSet<QueuedNotification> QueuedNotifications => Set<QueuedNotification>();

    public DbSet<ImageReport> ImageReports => Set<ImageReport>();

    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<ClubRecord> ClubRecords => Set<ClubRecord>();

    public DbSet<Wager> Wagers => Set<Wager>();

    public DbSet<ChampionshipBilling> ChampionshipBillings => Set<ChampionshipBilling>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<ExpenseSplit> ExpenseSplits => Set<ExpenseSplit>();

    public async Task SaveAsync(CancellationToken ct) => await SaveChangesAsync(ct);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        BumpVersions();
        var hasNotifications = ChangeTracker.Entries<QueuedNotification>().Any(e => e.State == EntityState.Added);
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (hasNotifications)
        {
            signal?.Set();
        }

        return saved;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        builder.Entity<AppUser>().ToTable("users");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Enums como texto: o banco fica legível e a ordem no código pode mudar.
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(40);
        configuration.Properties<DateTimeOffset>().HaveConversion<UtcConverter>();
        configuration.Properties<string>().HaveMaxLength(256);
    }

    /// <summary>
    /// Sobe a versão da raiz quando ela ou qualquer parte dela muda. Só a linha da raiz não basta:
    /// uma inscrição nova grava em <c>game_entries</c> sem tocar em <c>game_days</c>.
    /// </summary>
    private void BumpVersions()
    {
        ChangeTracker.DetectChanges();
        var changed = ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(RootOf).OfType<AggregateRoot>().ToHashSet();

        foreach (var root in changed)
        {
            var entry = Entry(root);
            if (entry.State is EntityState.Unchanged or EntityState.Modified)
            {
                var version = entry.Property(nameof(AggregateRoot.Version));
                version.CurrentValue = (int)version.OriginalValue! + 1;
            }
        }
    }

    private object? RootOf(EntityEntry entry)
    {
        if (entry.Metadata.FindOwnership() is not { } ownership)
        {
            return entry.Entity;
        }

        var ownerId = entry.Property(ownership.Properties[0].Name).CurrentValue;
        return ChangeTracker.Entries<AggregateRoot>().FirstOrDefault(
            e => e.Metadata == ownership.PrincipalEntityType && Equals(e.Entity.Id, ownerId))?.Entity;
    }
}
