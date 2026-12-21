using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FormerPlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "championship_former_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    positions = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true),
                    left_with_club = table.Column<bool>(type: "boolean", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_former_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_former_players_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_former_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_championship_former_players_championship_id_person_id",
                schema: "app",
                table: "championship_former_players",
                columns: new[] { "championship_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_former_players_person_id",
                schema: "app",
                table: "championship_former_players",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "championship_former_players",
                schema: "app");
        }
    }
}
