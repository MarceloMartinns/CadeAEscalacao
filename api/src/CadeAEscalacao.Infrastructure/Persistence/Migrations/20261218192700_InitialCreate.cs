using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "app");

            migrationBuilder.CreateTable(
                name: "clubs",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clubs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    security_stamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    concurrency_stamp = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    phone_number = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    access_failed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "championships",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    players_per_side = table.Column<int>(type: "integer", nullable: false),
                    match_day = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    location = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    points_draw = table.Column<int>(type: "integer", nullable: false),
                    points_loss = table.Column<int>(type: "integer", nullable: false),
                    points_tie_break_loss = table.Column<int>(type: "integer", nullable: true),
                    points_tie_break_win = table.Column<int>(type: "integer", nullable: true),
                    points_win = table.Column<int>(type: "integer", nullable: false),
                    fixed_substitutes_first = table.Column<bool>(type: "boolean", nullable: false),
                    substitute_order = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    recent_games = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championships", x => x.id);
                    table.ForeignKey(
                        name: "fk_championships_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "club_skills",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_skills", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_skills_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "teams",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    modality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    color = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => x.id);
                    table.ForeignKey(
                        name: "fk_teams_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournaments",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    organizer_club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    format = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    double_round = table.Column<bool>(type: "boolean", nullable: false),
                    group_count = table.Column<int>(type: "integer", nullable: false),
                    qualifiers_per_group = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    champion_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    points_draw = table.Column<int>(type: "integer", nullable: false),
                    points_loss = table.Column<int>(type: "integer", nullable: false),
                    points_tie_break_loss = table.Column<int>(type: "integer", nullable: true),
                    points_tie_break_win = table.Column<int>(type: "integer", nullable: true),
                    points_win = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournaments", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournaments_clubs_organizer_club_id",
                        column: x => x.organizer_club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "people",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nickname = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    first_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    last_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    weight_kg = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    height_cm = table.Column<int>(type: "integer", nullable: true),
                    birth_date = table.Column<DateOnly>(type: "date", nullable: true),
                    preferred_foot = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    preferred_hand = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_people", x => x.id);
                    table.ForeignKey(
                        name: "fk_people_asp_net_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "app",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "user_claims",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    claim_type = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    claim_value = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_claims", x => x.id);
                    table.ForeignKey(
                        name: "fk_user_claims_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "app",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_logins",
                schema: "app",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    provider_key = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    provider_display_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_logins", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "fk_user_logins_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "app",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_tokens",
                schema: "app",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    login_provider = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    value = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_tokens", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "fk_user_tokens_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "app",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "championship_seasons",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    ends_on = table.Column<DateOnly>(type: "date", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_seasons", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_seasons_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "game_days",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    coach_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    partner_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    score_a = table.Column<int>(type: "integer", nullable: true),
                    score_b = table.Column<int>(type: "integer", nullable: true),
                    difference = table.Column<int>(type: "integer", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_days", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_days_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "friendlies",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    opponent_club_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opponent_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    opponent_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    plays_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    location = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    score = table.Column<int>(type: "integer", nullable: true),
                    opponent_score = table.Column<int>(type: "integer", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_friendlies", x => x.id);
                    table.ForeignKey(
                        name: "fk_friendlies_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_friendlies_clubs_opponent_club_id",
                        column: x => x.opponent_club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_friendlies_teams_opponent_team_id",
                        column: x => x.opponent_team_id,
                        principalSchema: "app",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_friendlies_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "app",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_clubs",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_clubs", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_clubs_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_clubs_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_fixtures",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_knockout = table.Column<bool>(type: "boolean", nullable: false),
                    round = table.Column<int>(type: "integer", nullable: false),
                    slot = table.Column<int>(type: "integer", nullable: false),
                    group_number = table.Column<int>(type: "integer", nullable: true),
                    home_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    away_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    plays_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    home_score = table.Column<int>(type: "integer", nullable: true),
                    away_score = table.Column<int>(type: "integer", nullable: true),
                    home_penalties = table.Column<int>(type: "integer", nullable: true),
                    away_penalties = table.Column<int>(type: "integer", nullable: true),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_fixtures", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_fixtures_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_teams",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_number = table.Column<int>(type: "integer", nullable: true),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_teams", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_teams_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "app",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_teams_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "championship_pairs",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_id = table.Column<Guid>(type: "uuid", nullable: false),
                    second_id = table.Column<Guid>(type: "uuid", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_pairs", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_pairs_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_pairs_people_first_id",
                        column: x => x.first_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_championship_pairs_people_second_id",
                        column: x => x.second_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "championship_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    positions = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true),
                    rotation_order = table.Column<int>(type: "integer", nullable: true),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_players_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "club_join_requests",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_join_requests", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_join_requests_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_club_join_requests_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "club_members",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_members", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_members_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_club_members_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "skill_votes",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    skill_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_skill_votes", x => x.id);
                    table.ForeignKey(
                        name: "fk_skill_votes_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_skill_votes_people_target_id",
                        column: x => x.target_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_skill_votes_people_voter_id",
                        column: x => x.voter_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "team_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_team_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_team_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_players_teams_team_id",
                        column: x => x.team_id,
                        principalSchema: "app",
                        principalTable: "teams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "game_entries",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    order = table.Column<int>(type: "integer", nullable: false),
                    has_reserved_spot = table.Column<bool>(type: "boolean", nullable: false),
                    is_out = table.Column<bool>(type: "boolean", nullable: false),
                    is_playing = table.Column<bool>(type: "boolean", nullable: false),
                    side = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    game_day_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_entries_game_days_game_day_id",
                        column: x => x.game_day_id,
                        principalSchema: "app",
                        principalTable: "game_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_game_entries_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_championship_pairs_championship_id",
                schema: "app",
                table: "championship_pairs",
                column: "championship_id");

            migrationBuilder.CreateIndex(
                name: "ix_championship_pairs_first_id",
                schema: "app",
                table: "championship_pairs",
                column: "first_id");

            migrationBuilder.CreateIndex(
                name: "ix_championship_pairs_second_id",
                schema: "app",
                table: "championship_pairs",
                column: "second_id");

            migrationBuilder.CreateIndex(
                name: "ix_championship_players_championship_id_person_id",
                schema: "app",
                table: "championship_players",
                columns: new[] { "championship_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_players_person_id",
                schema: "app",
                table: "championship_players",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_championship_seasons_championship_id",
                schema: "app",
                table: "championship_seasons",
                column: "championship_id");

            migrationBuilder.CreateIndex(
                name: "ix_championships_club_id",
                schema: "app",
                table: "championships",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_join_requests_club_id_person_id",
                schema: "app",
                table: "club_join_requests",
                columns: new[] { "club_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_club_join_requests_person_id",
                schema: "app",
                table: "club_join_requests",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_members_club_id_person_id",
                schema: "app",
                table: "club_members",
                columns: new[] { "club_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_club_members_person_id",
                schema: "app",
                table: "club_members",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_skills_club_id",
                schema: "app",
                table: "club_skills",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_friendlies_club_id",
                schema: "app",
                table: "friendlies",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_friendlies_opponent_club_id",
                schema: "app",
                table: "friendlies",
                column: "opponent_club_id");

            migrationBuilder.CreateIndex(
                name: "ix_friendlies_opponent_team_id",
                schema: "app",
                table: "friendlies",
                column: "opponent_team_id");

            migrationBuilder.CreateIndex(
                name: "ix_friendlies_team_id",
                schema: "app",
                table: "friendlies",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_game_days_championship_id_date",
                schema: "app",
                table: "game_days",
                columns: new[] { "championship_id", "date" },
                unique: true,
                filter: "status <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "ix_game_entries_game_day_id_person_id",
                schema: "app",
                table: "game_entries",
                columns: new[] { "game_day_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_game_entries_person_id",
                schema: "app",
                table: "game_entries",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_people_user_id",
                schema: "app",
                table: "people",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_skill_votes_club_id_skill_id_voter_id_target_id",
                schema: "app",
                table: "skill_votes",
                columns: new[] { "club_id", "skill_id", "voter_id", "target_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_skill_votes_target_id",
                schema: "app",
                table: "skill_votes",
                column: "target_id");

            migrationBuilder.CreateIndex(
                name: "ix_skill_votes_voter_id",
                schema: "app",
                table: "skill_votes",
                column: "voter_id");

            migrationBuilder.CreateIndex(
                name: "ix_team_players_person_id",
                schema: "app",
                table: "team_players",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_team_players_team_id_person_id",
                schema: "app",
                table: "team_players",
                columns: new[] { "team_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_teams_club_id",
                schema: "app",
                table: "teams",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_clubs_club_id",
                schema: "app",
                table: "tournament_clubs",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_clubs_tournament_id_club_id",
                schema: "app",
                table: "tournament_clubs",
                columns: new[] { "tournament_id", "club_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_fixtures_tournament_id",
                schema: "app",
                table: "tournament_fixtures",
                column: "tournament_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_teams_team_id",
                schema: "app",
                table: "tournament_teams",
                column: "team_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_teams_tournament_id_team_id",
                schema: "app",
                table: "tournament_teams",
                columns: new[] { "tournament_id", "team_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_organizer_club_id",
                schema: "app",
                table: "tournaments",
                column: "organizer_club_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_claims_user_id",
                schema: "app",
                table: "user_claims",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_user_logins_user_id",
                schema: "app",
                table: "user_logins",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "app",
                table: "users",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "app",
                table: "users",
                column: "normalized_user_name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "championship_pairs",
                schema: "app");

            migrationBuilder.DropTable(
                name: "championship_players",
                schema: "app");

            migrationBuilder.DropTable(
                name: "championship_seasons",
                schema: "app");

            migrationBuilder.DropTable(
                name: "club_join_requests",
                schema: "app");

            migrationBuilder.DropTable(
                name: "club_members",
                schema: "app");

            migrationBuilder.DropTable(
                name: "club_skills",
                schema: "app");

            migrationBuilder.DropTable(
                name: "friendlies",
                schema: "app");

            migrationBuilder.DropTable(
                name: "game_entries",
                schema: "app");

            migrationBuilder.DropTable(
                name: "skill_votes",
                schema: "app");

            migrationBuilder.DropTable(
                name: "team_players",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_clubs",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_fixtures",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_teams",
                schema: "app");

            migrationBuilder.DropTable(
                name: "user_claims",
                schema: "app");

            migrationBuilder.DropTable(
                name: "user_logins",
                schema: "app");

            migrationBuilder.DropTable(
                name: "user_tokens",
                schema: "app");

            migrationBuilder.DropTable(
                name: "game_days",
                schema: "app");

            migrationBuilder.DropTable(
                name: "people",
                schema: "app");

            migrationBuilder.DropTable(
                name: "teams",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournaments",
                schema: "app");

            migrationBuilder.DropTable(
                name: "championships",
                schema: "app");

            migrationBuilder.DropTable(
                name: "users",
                schema: "app");

            migrationBuilder.DropTable(
                name: "clubs",
                schema: "app");
        }
    }
}
