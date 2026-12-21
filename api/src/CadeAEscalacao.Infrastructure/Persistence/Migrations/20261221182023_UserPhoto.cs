using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UserPhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "photo_path",
                schema: "app",
                table: "people",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            // Escudos e fotos no Supabase Storage. Qualquer pessoa lê; sem política de escrita, só a chave secreta da API grava.
            migrationBuilder.Sql("""
                INSERT INTO storage.buckets (id, name, public, file_size_limit, allowed_mime_types)
                VALUES ('imagens', 'imagens', true, 2097152, ARRAY['image/png', 'image/jpeg', 'image/webp'])
                ON CONFLICT (id) DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "photo_path",
                schema: "app",
                table: "people");
        }
    }
}
