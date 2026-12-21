using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClubCrestAndVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "crest_path",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_public",
                schema: "app",
                table: "clubs",
                type: "boolean",
                nullable: false,
                // Os clubes que já existiam continuam aparecendo na busca.
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "crest_path",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "is_public",
                schema: "app",
                table: "clubs");
        }
    }
}
