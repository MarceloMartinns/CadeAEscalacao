using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeamLooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "team_a_color",
                schema: "app",
                table: "championships",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "team_a_name",
                schema: "app",
                table: "championships",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "team_b_color",
                schema: "app",
                table: "championships",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "team_b_name",
                schema: "app",
                table: "championships",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "team_a_color",
                schema: "app",
                table: "championships");

            migrationBuilder.DropColumn(
                name: "team_a_name",
                schema: "app",
                table: "championships");

            migrationBuilder.DropColumn(
                name: "team_b_color",
                schema: "app",
                table: "championships");

            migrationBuilder.DropColumn(
                name: "team_b_name",
                schema: "app",
                table: "championships");
        }
    }
}
