using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OpenTournaments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Apaga, a pedido do dono, o único campeonato por equipe que existia: aberto a outros clubes, sem equipes nem jogos.
            migrationBuilder.Sql("DELETE FROM app.tournaments WHERE id = '01a29b56-c872-74be-b188-aa3fafede5df';");
            // As inscrições antigas não têm como virar as novas: com qualquer outro campeonato, é melhor parar aqui.
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS (SELECT 1 FROM app.tournaments) OR EXISTS (SELECT 1 FROM app.teams) THEN RAISE EXCEPTION 'Ainda ha campeonatos por equipe ou equipes no formato antigo.'; END IF; END $$;");

            migrationBuilder.DropForeignKey(
                name: "fk_tournaments_clubs_organizer_club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropTable(
                name: "team_players",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_clubs",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_teams",
                schema: "app");

            migrationBuilder.DropTable(
                name: "teams",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "ix_tournaments_organizer_club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "organizer_club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.RenameColumn(
                name: "champion_team_id",
                schema: "app",
                table: "tournaments",
                newName: "champion_id");

            migrationBuilder.RenameColumn(
                name: "home_team_id",
                schema: "app",
                table: "tournament_fixtures",
                newName: "home_id");

            migrationBuilder.RenameColumn(
                name: "away_team_id",
                schema: "app",
                table: "tournament_fixtures",
                newName: "away_id");

            migrationBuilder.AlterColumn<string>(
                name: "modality",
                schema: "app",
                table: "tournaments",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40);

            migrationBuilder.AddColumn<bool>(
                name: "allows_draw",
                schema: "app",
                table: "tournaments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "creator_id",
                schema: "app",
                table: "tournaments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "club_id",
                schema: "app",
                table: "tournaments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                schema: "app",
                table: "tournaments",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_public",
                schema: "app",
                table: "tournaments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "app",
                table: "tournaments",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "sport",
                schema: "app",
                table: "tournaments",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "tournament_entrants",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: true),
                    club_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    color = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    group_number = table.Column<int>(type: "integer", nullable: true),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_entrants", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_entrants_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_entrants_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_entrants_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_organizers",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_organizers", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_organizers_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_organizers_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tournament_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entrant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    tournament_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tournament_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_tournament_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tournament_players_tournaments_tournament_id",
                        column: x => x.tournament_id,
                        principalSchema: "app",
                        principalTable: "tournaments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_club_id",
                schema: "app",
                table: "tournaments",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_creator_id",
                schema: "app",
                table: "tournaments",
                column: "creator_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_is_public",
                schema: "app",
                table: "tournaments",
                column: "is_public");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_entrants_club_id",
                schema: "app",
                table: "tournament_entrants",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_entrants_person_id",
                schema: "app",
                table: "tournament_entrants",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_entrants_tournament_id_club_id",
                schema: "app",
                table: "tournament_entrants",
                columns: new[] { "tournament_id", "club_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_entrants_tournament_id_person_id",
                schema: "app",
                table: "tournament_entrants",
                columns: new[] { "tournament_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_organizers_person_id",
                schema: "app",
                table: "tournament_organizers",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_organizers_tournament_id_person_id",
                schema: "app",
                table: "tournament_organizers",
                columns: new[] { "tournament_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tournament_players_person_id",
                schema: "app",
                table: "tournament_players",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_tournament_players_tournament_id_person_id",
                schema: "app",
                table: "tournament_players",
                columns: new[] { "tournament_id", "person_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_tournaments_clubs_club_id",
                schema: "app",
                table: "tournaments",
                column: "club_id",
                principalSchema: "app",
                principalTable: "clubs",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_tournaments_people_creator_id",
                schema: "app",
                table: "tournaments",
                column: "creator_id",
                principalSchema: "app",
                principalTable: "people",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_tournaments_clubs_club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropForeignKey(
                name: "fk_tournaments_people_creator_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropTable(
                name: "tournament_entrants",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_organizers",
                schema: "app");

            migrationBuilder.DropTable(
                name: "tournament_players",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "ix_tournaments_club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropIndex(
                name: "ix_tournaments_creator_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropIndex(
                name: "ix_tournaments_is_public",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "allows_draw",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "creator_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "club_id",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "description",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "is_public",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "kind",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "sport",
                schema: "app",
                table: "tournaments");

            migrationBuilder.RenameColumn(
                name: "champion_id",
                schema: "app",
                table: "tournaments",
                newName: "champion_team_id");

            migrationBuilder.RenameColumn(
                name: "home_id",
                schema: "app",
                table: "tournament_fixtures",
                newName: "home_team_id");

            migrationBuilder.RenameColumn(
                name: "away_id",
                schema: "app",
                table: "tournament_fixtures",
                newName: "away_team_id");

            migrationBuilder.AlterColumn<string>(
                name: "modality",
                schema: "app",
                table: "tournaments",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldNullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "organizer_club_id",
                schema: "app",
                table: "tournaments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "teams",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    color = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    modality = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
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
                name: "tournament_teams",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_number = table.Column<int>(type: "integer", nullable: true),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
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

            migrationBuilder.CreateIndex(
                name: "ix_tournaments_organizer_club_id",
                schema: "app",
                table: "tournaments",
                column: "organizer_club_id");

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

            migrationBuilder.AddForeignKey(
                name: "fk_tournaments_clubs_organizer_club_id",
                schema: "app",
                table: "tournaments",
                column: "organizer_club_id",
                principalSchema: "app",
                principalTable: "clubs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
