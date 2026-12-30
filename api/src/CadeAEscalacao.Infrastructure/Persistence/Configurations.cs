using System.Linq.Expressions;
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
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CadeAEscalacao.Infrastructure.Persistence;

/// <summary>O Postgres só aceita <c>timestamptz</c> em UTC.</summary>
internal sealed class UtcConverter() : ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v);

internal static class ConfigurationExtensions
{
    /// <summary>Chave gerada pelo domínio e versão para detectar gravações simultâneas.</summary>
    public static void IsAggregate<T>(this EntityTypeBuilder<T> builder, string table)
        where T : AggregateRoot
    {
        builder.ToTable(table);
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Version).IsConcurrencyToken();
    }

    /// <summary>Parte do agregado em tabela própria, apagada junto com a raiz.</summary>
    public static void HasParts<TRoot, TPart>(
        this EntityTypeBuilder<TRoot> builder,
        Expression<Func<TRoot, IEnumerable<TPart>?>> parts,
        string table,
        string rootKey,
        Action<OwnedNavigationBuilder<TRoot, TPart>>? configure = null)
        where TRoot : class
        where TPart : class =>
        builder.OwnsMany(parts, part =>
        {
            part.ToTable(table);
            part.WithOwner().HasForeignKey(rootKey);
            part.HasKey("Id");
            part.Property<Guid>("Id").ValueGeneratedNever();
            configure?.Invoke(part);
        });

    /// <summary>Referência a uma pessoa: não deixa apagar quem tem histórico.</summary>
    public static void RefersToPerson<TRoot, TPart>(this OwnedNavigationBuilder<TRoot, TPart> part, string property)
        where TRoot : class
        where TPart : class =>
        part.HasOne(typeof(Person)).WithMany().HasForeignKey(property).OnDelete(DeleteBehavior.Restrict);

    public static void IsScoring(this ComplexPropertyBuilder<ScoringRule> scoring)
    {
        scoring.Property(s => s.Win).HasColumnName("points_win");
        scoring.Property(s => s.Draw).HasColumnName("points_draw");
        scoring.Property(s => s.Loss).HasColumnName("points_loss");
        scoring.Property(s => s.TieBreakWin).HasColumnName("points_tie_break_win");
        scoring.Property(s => s.TieBreakLoss).HasColumnName("points_tie_break_loss");
    }
}

/// <summary>Lista de enums numa coluna de texto, separada por vírgulas.</summary>
internal static class EnumList<T>
    where T : struct, Enum
{
    public static readonly ValueConverter<List<T>, string> Converter = new(
        list => string.Join(',', list),
        text => text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<T>).ToList());

    public static readonly ValueComparer<List<T>> Comparer = new(
        (a, b) => a!.SequenceEqual(b!), list => list.Aggregate(0, (hash, p) => HashCode.Combine(hash, p)), list => list.ToList());
}

/// <summary>Posições por modalidade numa coluna de texto: "Futsal:Goalkeeper,Football11:CenterBack".</summary>
internal static class SportPositionList
{
    public static readonly ValueConverter<List<SportPosition>, string> Converter = new(
        list => string.Join(',', list.Select(p => $"{p.Modality}:{p.Position}")),
        text => text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Parse).ToList());

    public static readonly ValueComparer<List<SportPosition>> Comparer = new(
        (a, b) => a!.SequenceEqual(b!), list => list.Aggregate(0, (hash, p) => HashCode.Combine(hash, p)), list => list.ToList());

    private static SportPosition Parse(string text)
    {
        var parts = text.Split(':');
        return new(Enum.Parse<Modality>(parts[0]), Enum.Parse<Position>(parts[1]));
    }
}

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.IsAggregate("people");
        builder.Ignore(p => p.HasAccount);
        builder.Ignore(p => p.HasProfile);
        builder.Property(p => p.Modalities).HasConversion(EnumList<Modality>.Converter, EnumList<Modality>.Comparer).HasDefaultValue(new List<Modality>());
        builder.Property(p => p.Positions).HasConversion(SportPositionList.Converter, SportPositionList.Comparer).HasDefaultValue(new List<SportPosition>());
        builder.Property(p => p.MutedNotifications)
            .HasConversion(EnumList<NotificationKind>.Converter, EnumList<NotificationKind>.Comparer).HasDefaultValue(new List<NotificationKind>());
        builder.Property(p => p.WeightKg).HasPrecision(5, 2);
        builder.HasIndex(p => p.UserId).IsUnique();
        builder.HasOne<AppUser>().WithOne().HasForeignKey<Person>(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> builder)
    {
        builder.IsAggregate("push_devices");
        builder.Property(d => d.Endpoint).HasMaxLength(1000);
        builder.Property(d => d.P256dh).HasMaxLength(200);
        builder.Property(d => d.Auth).HasMaxLength(100);
        builder.HasIndex(d => d.Endpoint).IsUnique();
        builder.HasIndex(d => d.PersonId);
        builder.HasOne<Person>().WithMany().HasForeignKey(d => d.PersonId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class QueuedNotificationConfiguration : IEntityTypeConfiguration<QueuedNotification>
{
    public void Configure(EntityTypeBuilder<QueuedNotification> builder)
    {
        builder.IsAggregate("queued_notifications");
        builder.Property(n => n.Body).HasMaxLength(500);
        builder.HasIndex(n => n.DueAt);
        builder.HasOne<Person>().WithMany().HasForeignKey(n => n.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PushDevice>().WithMany().HasForeignKey(n => n.DeviceId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ImageReportConfiguration : IEntityTypeConfiguration<ImageReport>
{
    public void Configure(EntityTypeBuilder<ImageReport> builder)
    {
        builder.IsAggregate("image_reports");
        builder.HasIndex(r => new { r.ImagePath, r.ReporterId }).IsUnique();
        builder.HasOne<Person>().WithMany().HasForeignKey(r => r.PersonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Club>().WithMany().HasForeignKey(r => r.ClubId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ClubConfiguration : IEntityTypeConfiguration<Club>
{
    public void Configure(EntityTypeBuilder<Club> builder)
    {
        builder.IsAggregate("clubs");
        builder.Ignore(c => c.PresidentId);
        builder.Property(c => c.Modalities).HasConversion(EnumList<Modality>.Converter, EnumList<Modality>.Comparer);
        builder.Property(c => c.HiddenSections)
            .HasConversion(EnumList<ClubSection>.Converter, EnumList<ClubSection>.Comparer).HasDefaultValue(new List<ClubSection>());
        builder.HasParts(c => c.Members, "club_members", "ClubId", m =>
        {
            m.Property(x => x.Positions).HasConversion(SportPositionList.Converter, SportPositionList.Comparer);
            m.HasIndex("ClubId", nameof(ClubMember.PersonId)).IsUnique();
            m.RefersToPerson(nameof(ClubMember.PersonId));
        });
        builder.HasParts(c => c.FormerMembers, "club_former_members", "ClubId", m =>
        {
            m.Property(x => x.Positions).HasConversion(SportPositionList.Converter, SportPositionList.Comparer);
            m.HasIndex("ClubId", nameof(FormerMember.PersonId)).IsUnique();
            m.RefersToPerson(nameof(FormerMember.PersonId));
        });
        builder.HasParts(c => c.Skills, "club_skills", "ClubId");
        builder.HasParts(c => c.JoinRequests, "club_join_requests", "ClubId", r =>
        {
            r.HasIndex("ClubId", nameof(JoinRequest.PersonId)).IsUnique();
            r.RefersToPerson(nameof(JoinRequest.PersonId));
        });
        builder.HasParts(c => c.Invitations, "club_invitations", "ClubId", i =>
        {
            i.HasIndex("ClubId", nameof(MemberInvitation.PersonId)).IsUnique();
            i.RefersToPerson(nameof(MemberInvitation.PersonId));
        });
    }
}

internal sealed class SkillVoteConfiguration : IEntityTypeConfiguration<SkillVote>
{
    public void Configure(EntityTypeBuilder<SkillVote> builder)
    {
        builder.ToTable("skill_votes");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.HasIndex(v => new { v.ClubId, v.SkillId, v.VoterId, v.TargetId }).IsUnique();
        builder.HasOne<Club>().WithMany().HasForeignKey(v => v.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(v => v.VoterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Person>().WithMany().HasForeignKey(v => v.TargetId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ChampionshipConfiguration : IEntityTypeConfiguration<Championship>
{
    public void Configure(EntityTypeBuilder<Championship> builder)
    {
        builder.IsAggregate("championships");
        builder.Ignore(c => c.Capacity);
        builder.Ignore(c => c.CoachRotation);
        builder.HasOne<Club>().WithMany().HasForeignKey(c => c.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.ComplexProperty(c => c.Scoring, s => s.IsScoring());
        builder.ComplexProperty(c => c.Substitutes, s =>
        {
            s.Property(p => p.Order).HasColumnName("substitute_order");
            s.Property(p => p.FixedFirst).HasColumnName("fixed_substitutes_first");
            s.Property(p => p.RecentGames).HasColumnName("recent_games");
        });
        builder.ComplexProperty(c => c.TeamA, t =>
        {
            t.Property(p => p.Name).HasColumnName("team_a_name");
            t.Property(p => p.Color).HasColumnName("team_a_color");
        });
        builder.ComplexProperty(c => c.TeamB, t =>
        {
            t.Property(p => p.Name).HasColumnName("team_b_name");
            t.Property(p => p.Color).HasColumnName("team_b_color");
        });
        builder.HasParts(c => c.CoachTurns, "championship_coach_turns", "ChampionshipId", t =>
        {
            t.HasIndex("ChampionshipId", nameof(CoachTurn.PersonId)).IsUnique();
            t.RefersToPerson(nameof(CoachTurn.PersonId));
        });
        builder.HasParts(c => c.Pairs, "championship_pairs", "ChampionshipId", p =>
        {
            p.RefersToPerson(nameof(PlayerPair.FirstId));
            p.RefersToPerson(nameof(PlayerPair.SecondId));
        });
        builder.HasParts(c => c.Seasons, "championship_seasons", "ChampionshipId", s =>
        {
            s.Ignore(x => x.Ranking);
            // Os valores padrão preenchem as temporadas que já existiam.
            s.Property(x => x.RankingCriteria).HasConversion(EnumList<RankingCriterion>.Converter, EnumList<RankingCriterion>.Comparer)
                .HasDefaultValue(RankingRule.Default.Criteria.ToList());
            s.Property(x => x.MinimumGames).HasDefaultValue(RankingRule.DefaultMinimumGames);
        });
    }
}

internal sealed class GameDayConfiguration : IEntityTypeConfiguration<GameDay>
{
    public void Configure(EntityTypeBuilder<GameDay> builder)
    {
        builder.IsAggregate("game_days");
        builder.HasOne<Championship>().WithMany().HasForeignKey(d => d.ChampionshipId).OnDelete(DeleteBehavior.Cascade);

        // Um jogo por data; cancelados não contam.
        builder.HasIndex(d => new { d.ChampionshipId, d.Date }).IsUnique().HasFilter("status <> 'Cancelled'");
        builder.HasParts(d => d.Entries, "game_entries", "GameDayId", e =>
        {
            e.HasIndex("GameDayId", nameof(GameEntry.PersonId)).IsUnique();
            e.RefersToPerson(nameof(GameEntry.PersonId));
        });
    }
}

internal sealed class GameBallotConfiguration : IEntityTypeConfiguration<GameBallot>
{
    public void Configure(EntityTypeBuilder<GameBallot> builder)
    {
        builder.IsAggregate("game_ballots");
        builder.HasOne<GameDay>().WithMany().HasForeignKey(b => b.GameDayId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(b => new { b.GameDayId, b.VoterEntryId }).IsUnique();
        builder.HasParts(b => b.Scores, "game_ballot_scores", "BallotId", s =>
            s.HasIndex("BallotId", nameof(BallotScore.EntryId)).IsUnique());
    }
}

internal sealed class TournamentConfiguration : IEntityTypeConfiguration<Tournament>
{
    public void Configure(EntityTypeBuilder<Tournament> builder)
    {
        builder.IsAggregate("tournaments");
        builder.Ignore(t => t.Competitors);
        builder.Property(t => t.Description).HasMaxLength(Tournament.MaxDescriptionLength);
        builder.HasIndex(t => t.IsPublic);
        builder.HasOne<Club>().WithMany().HasForeignKey(t => t.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(t => t.CreatorId).OnDelete(DeleteBehavior.Restrict);
        builder.ComplexProperty(t => t.Scoring, s => s.IsScoring());
        builder.HasParts(t => t.Organizers, "tournament_organizers", "TournamentId", o =>
        {
            o.HasIndex("TournamentId", nameof(TournamentOrganizer.PersonId)).IsUnique();
            o.RefersToPerson(nameof(TournamentOrganizer.PersonId));
        });
        builder.HasParts(t => t.Entrants, "tournament_entrants", "TournamentId", e =>
        {
            e.Property(x => x.Group).HasColumnName("group_number");
            e.HasIndex("TournamentId", nameof(Entrant.PersonId)).IsUnique();
            e.HasIndex("TournamentId", nameof(Entrant.ClubId)).IsUnique();
            e.RefersToPerson(nameof(Entrant.PersonId));
            e.HasOne(typeof(Club)).WithMany().HasForeignKey(nameof(Entrant.ClubId)).OnDelete(DeleteBehavior.Restrict);
        });
        builder.HasParts(t => t.Players, "tournament_players", "TournamentId", p =>
        {
            p.HasIndex("TournamentId", nameof(EntrantPlayer.PersonId)).IsUnique();
            p.RefersToPerson(nameof(EntrantPlayer.PersonId));
        });
        builder.HasParts(t => t.Fixtures, "tournament_fixtures", "TournamentId", f =>
        {
            f.Property(x => x.Group).HasColumnName("group_number");
            f.Ignore(x => x.HasResult);
            f.Ignore(x => x.WinnerId);
        });
        builder.HasParts(t => t.Stats, "tournament_player_stats", "TournamentId", s =>
            s.HasIndex(nameof(FixtureStats.FixtureId), nameof(FixtureStats.PlayerId)).IsUnique());
    }
}

internal sealed class FriendlyConfiguration : IEntityTypeConfiguration<Friendly>
{
    public void Configure(EntityTypeBuilder<Friendly> builder)
    {
        builder.IsAggregate("friendlies");
        builder.HasOne<Club>().WithMany().HasForeignKey(f => f.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Club>().WithMany().HasForeignKey(f => f.OpponentClubId).OnDelete(DeleteBehavior.Cascade);
        builder.Ignore(f => f.IsOpen);
        builder.HasParts(f => f.Entries, "friendly_entries", "FriendlyId", e =>
        {
            e.HasIndex("FriendlyId", nameof(FriendlyEntry.PersonId)).IsUnique();
            e.RefersToPerson(nameof(FriendlyEntry.PersonId));
        });
    }
}

internal sealed class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> builder)
    {
        builder.IsAggregate("topics");
        builder.Ignore(t => t.IsPoll);
        builder.Property(t => t.Title).HasMaxLength(120);
        builder.Property(t => t.Body).HasMaxLength(Topic.MaxBodyLength);
        builder.HasIndex(t => t.ClubId);
        builder.HasOne<Club>().WithMany().HasForeignKey(t => t.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(t => t.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasParts(t => t.Options, "topic_options", "TopicId");
        builder.HasParts(t => t.Votes, "topic_votes", "TopicId", v =>
        {
            v.HasIndex("TopicId", nameof(PollVote.PersonId)).IsUnique();
            v.RefersToPerson(nameof(PollVote.PersonId));
        });
        builder.HasParts(t => t.Comments, "topic_comments", "TopicId", c =>
        {
            c.Property(x => x.Text).HasMaxLength(Topic.MaxCommentLength);
            c.RefersToPerson(nameof(TopicComment.AuthorId));
        });
        builder.HasParts(t => t.Likes, "topic_likes", "TopicId", l =>
        {
            // Sem o filtro, o Postgres deixaria duas curtidas no tópico, porque nulo é diferente de nulo.
            l.HasIndex("TopicId", nameof(TopicLike.PersonId), nameof(TopicLike.CommentId)).IsUnique().AreNullsDistinct(false);
            l.RefersToPerson(nameof(TopicLike.PersonId));
        });
    }
}

internal sealed class ClubRecordConfiguration : IEntityTypeConfiguration<ClubRecord>
{
    public void Configure(EntityTypeBuilder<ClubRecord> builder)
    {
        builder.IsAggregate("club_records");
        builder.HasIndex(r => r.ClubId);
        builder.HasOne<Club>().WithMany().HasForeignKey(r => r.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasParts(r => r.Marks, "club_record_marks", "RecordId", m => m.RefersToPerson(nameof(RecordMark.PersonId)));
    }
}

internal sealed class ChampionshipBillingConfiguration : IEntityTypeConfiguration<ChampionshipBilling>
{
    public void Configure(EntityTypeBuilder<ChampionshipBilling> builder)
    {
        builder.IsAggregate("championship_billings");
        builder.HasIndex(b => b.ClubId);
        builder.HasIndex(b => b.ChampionshipId).IsUnique();
        builder.HasOne<Club>().WithMany().HasForeignKey(b => b.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Championship>().WithMany().HasForeignKey(b => b.ChampionshipId).OnDelete(DeleteBehavior.Cascade);
        builder.HasParts(b => b.Prices, "game_prices", "BillingId", p =>
        {
            p.Property(x => x.From).HasColumnName("starts_on");
            p.Property(x => x.Regular).HasPrecision(10, 2);
            p.Property(x => x.Guest).HasPrecision(10, 2);
        });
        builder.HasParts(b => b.Overrides, "charge_overrides", "BillingId", o =>
        {
            o.HasIndex(nameof(ChargeOverride.GameDayId), nameof(ChargeOverride.PersonId)).IsUnique();
            o.HasOne(typeof(GameDay)).WithMany().HasForeignKey(nameof(ChargeOverride.GameDayId)).OnDelete(DeleteBehavior.Cascade);
            o.RefersToPerson(nameof(ChargeOverride.PersonId));
        });
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.IsAggregate("ledger_entries");
        builder.HasIndex(e => new { e.ClubId, e.PersonId });
        builder.Property(e => e.Amount).HasPrecision(10, 2);
        builder.HasOne<Club>().WithMany().HasForeignKey(e => e.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(e => e.PersonId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ExpenseSplitConfiguration : IEntityTypeConfiguration<ExpenseSplit>
{
    public void Configure(EntityTypeBuilder<ExpenseSplit> builder)
    {
        builder.IsAggregate("expense_splits");
        builder.HasIndex(s => s.ClubId);
        builder.Property(s => s.Total).HasPrecision(10, 2);
        builder.HasOne<Club>().WithMany().HasForeignKey(s => s.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasParts(s => s.Shares, "expense_shares", "SplitId", p =>
        {
            p.Property(x => x.Amount).HasPrecision(10, 2);
            p.HasIndex("SplitId", nameof(SplitShare.PersonId)).IsUnique();
            p.RefersToPerson(nameof(SplitShare.PersonId));
        });
    }
}

internal sealed class WagerConfiguration : IEntityTypeConfiguration<Wager>
{
    public void Configure(EntityTypeBuilder<Wager> builder)
    {
        builder.ToTable("wagers");
        builder.Property(w => w.Id).ValueGeneratedNever();
        builder.HasIndex(w => new { w.ClubId, w.PersonId, w.FriendlyId, w.SeasonId }).IsUnique().AreNullsDistinct(false);
        builder.HasOne<Club>().WithMany().HasForeignKey(w => w.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Person>().WithMany().HasForeignKey(w => w.PersonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Friendly>().WithMany().HasForeignKey(w => w.FriendlyId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Championship>().WithMany().HasForeignKey(w => w.ChampionshipId).OnDelete(DeleteBehavior.Cascade);
    }
}
