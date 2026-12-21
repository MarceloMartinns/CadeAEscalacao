using System.Linq.Expressions;
using CadeAEscalacao.Domain.Championships;
using CadeAEscalacao.Domain.Clubs;
using CadeAEscalacao.Domain.Common;
using CadeAEscalacao.Domain.Friendlies;
using CadeAEscalacao.Domain.GameDays;
using CadeAEscalacao.Domain.People;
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

internal sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
    public void Configure(EntityTypeBuilder<Person> builder)
    {
        builder.IsAggregate("people");
        builder.Ignore(p => p.HasAccount);
        builder.Ignore(p => p.HasProfile);
        builder.Property(p => p.Modalities).HasConversion(EnumList<Modality>.Converter, EnumList<Modality>.Comparer).HasDefaultValue(new List<Modality>());
        builder.Property(p => p.WeightKg).HasPrecision(5, 2);
        builder.HasIndex(p => p.UserId).IsUnique();
        builder.HasOne<AppUser>().WithOne().HasForeignKey<Person>(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClubConfiguration : IEntityTypeConfiguration<Club>
{
    public void Configure(EntityTypeBuilder<Club> builder)
    {
        builder.IsAggregate("clubs");
        builder.Ignore(c => c.PresidentId);
        builder.Property(c => c.Modalities).HasConversion(EnumList<Modality>.Converter, EnumList<Modality>.Comparer);
        builder.HasParts(c => c.Members, "club_members", "ClubId", m =>
        {
            m.HasIndex("ClubId", nameof(ClubMember.PersonId)).IsUnique();
            m.RefersToPerson(nameof(ClubMember.PersonId));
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

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.IsAggregate("teams");
        builder.HasOne<Club>().WithMany().HasForeignKey(t => t.ClubId).OnDelete(DeleteBehavior.Cascade);
        builder.HasParts(t => t.Players, "team_players", "TeamId", p =>
        {
            p.HasIndex("TeamId", nameof(TeamPlayer.PersonId)).IsUnique();
            p.RefersToPerson(nameof(TeamPlayer.PersonId));
        });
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
        builder.HasParts(c => c.Roster, "championship_players", "ChampionshipId", p =>
        {
            p.Property(x => x.Positions).HasConversion(EnumList<Position>.Converter, EnumList<Position>.Comparer);
            p.HasIndex("ChampionshipId", nameof(RosterPlayer.PersonId)).IsUnique();
            p.RefersToPerson(nameof(RosterPlayer.PersonId));
        });
        builder.HasParts(c => c.FormerPlayers, "championship_former_players", "ChampionshipId", p =>
        {
            p.Property(x => x.Positions).HasConversion(EnumList<Position>.Converter, EnumList<Position>.Comparer);
            p.HasIndex("ChampionshipId", nameof(FormerPlayer.PersonId)).IsUnique();
            p.RefersToPerson(nameof(FormerPlayer.PersonId));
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
        builder.HasOne<Club>().WithMany().HasForeignKey(t => t.OrganizerClubId).OnDelete(DeleteBehavior.Restrict);
        builder.ComplexProperty(t => t.Scoring, s => s.IsScoring());
        builder.HasParts(t => t.Invitations, "tournament_clubs", "TournamentId", i =>
        {
            i.HasIndex("TournamentId", nameof(ClubInvitation.ClubId)).IsUnique();
            i.HasOne(typeof(Club)).WithMany().HasForeignKey(nameof(ClubInvitation.ClubId)).OnDelete(DeleteBehavior.Restrict);
        });
        builder.HasParts(t => t.Teams, "tournament_teams", "TournamentId", t =>
        {
            t.Property(x => x.Group).HasColumnName("group_number");
            t.HasIndex("TournamentId", nameof(TournamentTeam.TeamId)).IsUnique();
            t.HasOne(typeof(Team)).WithMany().HasForeignKey(nameof(TournamentTeam.TeamId)).OnDelete(DeleteBehavior.Restrict);
        });
        builder.HasParts(t => t.Fixtures, "tournament_fixtures", "TournamentId", f =>
        {
            f.Property(x => x.Group).HasColumnName("group_number");
            f.Ignore(x => x.HasResult);
            f.Ignore(x => x.WinnerId);
        });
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
