using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GameBallots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "game_ballots",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    game_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    voter_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    best_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    worst_entry_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_ballots", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_ballots_game_days_game_day_id",
                        column: x => x.game_day_id,
                        principalSchema: "app",
                        principalTable: "game_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "game_ballot_scores",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: false),
                    ballot_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_ballot_scores", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_ballot_scores_game_ballots_ballot_id",
                        column: x => x.ballot_id,
                        principalSchema: "app",
                        principalTable: "game_ballots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_game_ballot_scores_ballot_id_entry_id",
                schema: "app",
                table: "game_ballot_scores",
                columns: new[] { "ballot_id", "entry_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_game_ballots_game_day_id_voter_entry_id",
                schema: "app",
                table: "game_ballots",
                columns: new[] { "game_day_id", "voter_entry_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "game_ballot_scores",
                schema: "app");

            migrationBuilder.DropTable(
                name: "game_ballots",
                schema: "app");
        }
    }
}
