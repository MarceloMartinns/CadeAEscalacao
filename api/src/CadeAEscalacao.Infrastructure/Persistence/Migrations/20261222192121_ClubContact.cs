using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClubContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contact",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_contact_hidden",
                schema: "app",
                table: "clubs",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "pix_key",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "contact",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "is_contact_hidden",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "pix_key",
                schema: "app",
                table: "clubs");
        }
    }
}
