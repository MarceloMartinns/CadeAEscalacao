using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClubFriendlies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // O amistoso deixou de ser de equipe. Se houver algum salvo, para aqui em vez de perder as equipes dele.
            migrationBuilder.Sql(
                "DO $$ BEGIN IF EXISTS (SELECT 1 FROM app.friendlies) THEN RAISE EXCEPTION 'Existem amistosos salvos; nada foi alterado.'; END IF; END $$;");

            migrationBuilder.DropForeignKey(
                name: "fk_friendlies_teams_opponent_team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.DropForeignKey(
                name: "fk_friendlies_teams_team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.DropIndex(
                name: "ix_friendlies_opponent_team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.DropIndex(
                name: "ix_friendlies_team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.DropColumn(
                name: "opponent_team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.DropColumn(
                name: "team_id",
                schema: "app",
                table: "friendlies");

            migrationBuilder.AddColumn<int>(
                name: "max_players",
                schema: "app",
                table: "friendlies",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "friendly_entries",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_going = table.Column<bool>(type: "boolean", nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false),
                    friendly_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_friendly_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_friendly_entries_friendlies_friendly_id",
                        column: x => x.friendly_id,
                        principalSchema: "app",
                        principalTable: "friendlies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_friendly_entries_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_friendly_entries_friendly_id_person_id",
                schema: "app",
                table: "friendly_entries",
                columns: new[] { "friendly_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_friendly_entries_person_id",
                schema: "app",
                table: "friendly_entries",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "friendly_entries",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "max_players",
                schema: "app",
                table: "friendlies");

            migrationBuilder.AddColumn<Guid>(
                name: "opponent_team_id",
                schema: "app",
                table: "friendlies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "team_id",
                schema: "app",
                table: "friendlies",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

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

            migrationBuilder.AddForeignKey(
                name: "fk_friendlies_teams_opponent_team_id",
                schema: "app",
                table: "friendlies",
                column: "opponent_team_id",
                principalSchema: "app",
                principalTable: "teams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_friendlies_teams_team_id",
                schema: "app",
                table: "friendlies",
                column: "team_id",
                principalSchema: "app",
                principalTable: "teams",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
