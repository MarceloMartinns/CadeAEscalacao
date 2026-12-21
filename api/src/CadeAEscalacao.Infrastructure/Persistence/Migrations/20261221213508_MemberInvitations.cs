using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemberInvitations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "club_invitations",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_invitations", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_invitations_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_club_invitations_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_club_invitations_club_id_person_id",
                schema: "app",
                table: "club_invitations",
                columns: new[] { "club_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_club_invitations_person_id",
                schema: "app",
                table: "club_invitations",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "club_invitations",
                schema: "app");
        }
    }
}
