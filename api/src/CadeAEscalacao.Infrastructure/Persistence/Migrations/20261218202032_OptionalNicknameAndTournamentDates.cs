using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OptionalNicknameAndTournamentDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ends_on",
                schema: "app",
                table: "tournaments",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateOnly>(
                name: "starts_on",
                schema: "app",
                table: "tournaments",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AlterColumn<string>(
                name: "nickname",
                schema: "app",
                table: "people",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ends_on",
                schema: "app",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "starts_on",
                schema: "app",
                table: "tournaments");

            migrationBuilder.AlterColumn<string>(
                name: "nickname",
                schema: "app",
                table: "people",
                type: "character varying(256)",
                maxLength: 256,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(256)",
                oldMaxLength: 256,
                oldNullable: true);
        }
    }
}
