using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PhotoReportsQueueAndPlayerStats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Renomeada, e não recriada, para manter os gols já lançados.
            migrationBuilder.RenameTable(
                name: "tournament_goals",
                schema: "app",
                newName: "tournament_player_stats",
                newSchema: "app");

            migrationBuilder.RenameColumn(
                name: "count",
                schema: "app",
                table: "tournament_player_stats",
                newName: "goals");

            migrationBuilder.Sql(
                """
                ALTER TABLE app.tournament_player_stats RENAME CONSTRAINT pk_tournament_goals TO pk_tournament_player_stats;
                ALTER TABLE app.tournament_player_stats RENAME CONSTRAINT fk_tournament_goals_tournaments_tournament_id TO fk_tournament_player_stats_tournaments_tournament_id;
                ALTER INDEX app.ix_tournament_goals_fixture_id_player_id RENAME TO ix_tournament_player_stats_fixture_id_player_id;
                ALTER INDEX app.ix_tournament_goals_tournament_id RENAME TO ix_tournament_player_stats_tournament_id;
                """);

            migrationBuilder.AddColumn<int>(
                name: "assists",
                schema: "app",
                table: "tournament_player_stats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "yellow_cards",
                schema: "app",
                table: "tournament_player_stats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "red_cards",
                schema: "app",
                table: "tournament_player_stats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "assists",
                schema: "app",
                table: "game_entries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "red_cards",
                schema: "app",
                table: "game_entries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "yellow_cards",
                schema: "app",
                table: "game_entries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "image_reports",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: true),
                    club_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: true),
                    image_path = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_dismissed = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_image_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_image_reports_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_image_reports_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_image_reports_people_reporter_id",
                        column: x => x.reporter_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "queued_notifications",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    body = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    url = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    due_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_queued_notifications", x => x.id);
                    table.ForeignKey(
                        name: "fk_queued_notifications_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_queued_notifications_push_devices_device_id",
                        column: x => x.device_id,
                        principalSchema: "app",
                        principalTable: "push_devices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_image_reports_club_id",
                schema: "app",
                table: "image_reports",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_image_reports_image_path_reporter_id",
                schema: "app",
                table: "image_reports",
                columns: new[] { "image_path", "reporter_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_image_reports_person_id",
                schema: "app",
                table: "image_reports",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_image_reports_reporter_id",
                schema: "app",
                table: "image_reports",
                column: "reporter_id");

            migrationBuilder.CreateIndex(
                name: "ix_queued_notifications_device_id",
                schema: "app",
                table: "queued_notifications",
                column: "device_id");

            migrationBuilder.CreateIndex(
                name: "ix_queued_notifications_due_at",
                schema: "app",
                table: "queued_notifications",
                column: "due_at");

            migrationBuilder.CreateIndex(
                name: "ix_queued_notifications_person_id",
                schema: "app",
                table: "queued_notifications",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "image_reports",
                schema: "app");

            migrationBuilder.DropTable(
                name: "queued_notifications",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "assists",
                schema: "app",
                table: "game_entries");

            migrationBuilder.DropColumn(
                name: "red_cards",
                schema: "app",
                table: "game_entries");

            migrationBuilder.DropColumn(
                name: "yellow_cards",
                schema: "app",
                table: "game_entries");

            migrationBuilder.DropColumn(
                name: "assists",
                schema: "app",
                table: "tournament_player_stats");

            migrationBuilder.DropColumn(
                name: "yellow_cards",
                schema: "app",
                table: "tournament_player_stats");

            migrationBuilder.DropColumn(
                name: "red_cards",
                schema: "app",
                table: "tournament_player_stats");

            migrationBuilder.RenameColumn(
                name: "goals",
                schema: "app",
                table: "tournament_player_stats",
                newName: "count");

            migrationBuilder.RenameTable(
                name: "tournament_player_stats",
                schema: "app",
                newName: "tournament_goals",
                newSchema: "app");

            migrationBuilder.Sql(
                """
                ALTER TABLE app.tournament_goals RENAME CONSTRAINT pk_tournament_player_stats TO pk_tournament_goals;
                ALTER TABLE app.tournament_goals RENAME CONSTRAINT fk_tournament_player_stats_tournaments_tournament_id TO fk_tournament_goals_tournaments_tournament_id;
                ALTER INDEX app.ix_tournament_player_stats_fixture_id_player_id RENAME TO ix_tournament_goals_fixture_id_player_id;
                ALTER INDEX app.ix_tournament_player_stats_tournament_id RENAME TO ix_tournament_goals_tournament_id;
                """);
        }
    }
}
