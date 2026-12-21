using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class JoinRostersOnJoiningTheClub : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "left_with_club",
                schema: "app",
                table: "championship_former_players");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "left_with_club",
                schema: "app",
                table: "championship_former_players",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }
    }
}
