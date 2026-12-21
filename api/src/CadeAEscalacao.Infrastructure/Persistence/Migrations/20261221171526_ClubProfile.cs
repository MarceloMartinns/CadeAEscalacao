using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClubProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "colors",
                schema: "app",
                table: "clubs",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<string>(
                name: "country",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "modalities",
                schema: "app",
                table: "clubs",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "nickname",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "region",
                schema: "app",
                table: "clubs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            // Clubes que já existiam: apelido igual ao nome, o verde do site e as modalidades que eles já jogam.
            migrationBuilder.Sql("""
                UPDATE app.clubs c SET
                    nickname = left(c.name, 40),
                    colors = ARRAY['#166534'],
                    country = 'BR',
                    modalities = coalesce(
                        (SELECT string_agg(m.modality, ',' ORDER BY array_position(
                                ARRAY['Football11', 'Football7', 'Futsal', 'Volleyball', 'Basketball'], m.modality::text))
                         FROM (SELECT modality FROM app.championships WHERE club_id = c.id
                               UNION SELECT modality FROM app.teams WHERE club_id = c.id) m),
                        'Football11,Football7,Futsal,Volleyball,Basketball');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "colors",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "country",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "modalities",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "nickname",
                schema: "app",
                table: "clubs");

            migrationBuilder.DropColumn(
                name: "region",
                schema: "app",
                table: "clubs");
        }
    }
}
