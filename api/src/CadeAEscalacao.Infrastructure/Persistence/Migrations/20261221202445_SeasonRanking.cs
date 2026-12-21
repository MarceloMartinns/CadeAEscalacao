using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeasonRanking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "minimum_games",
                schema: "app",
                table: "championship_seasons",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "ranking_criteria",
                schema: "app",
                table: "championship_seasons",
                type: "text",
                nullable: false,
                defaultValue: "Points,Games,Difference");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "minimum_games",
                schema: "app",
                table: "championship_seasons");

            migrationBuilder.DropColumn(
                name: "ranking_criteria",
                schema: "app",
                table: "championship_seasons");
        }
    }
}
