using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Finance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "left_on",
                schema: "app",
                table: "game_entries",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "championship_billings",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    notice_days = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_billings", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_billings_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_billings_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "expense_splits",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    total = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_splits", x => x.id);
                    table.ForeignKey(
                        name: "fk_expense_splits_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    note = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ledger_entries", x => x.id);
                    table.ForeignKey(
                        name: "fk_ledger_entries_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_ledger_entries_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "charge_overrides",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    game_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_charged = table.Column<bool>(type: "boolean", nullable: false),
                    billing_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_charge_overrides", x => x.id);
                    table.ForeignKey(
                        name: "fk_charge_overrides_championship_billings_billing_id",
                        column: x => x.billing_id,
                        principalSchema: "app",
                        principalTable: "championship_billings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_charge_overrides_game_days_game_day_id",
                        column: x => x.game_day_id,
                        principalSchema: "app",
                        principalTable: "game_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_charge_overrides_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "game_prices",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    starts_on = table.Column<DateOnly>(type: "date", nullable: false),
                    regular = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    guest = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    billing_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_game_prices", x => x.id);
                    table.ForeignKey(
                        name: "fk_game_prices_championship_billings_billing_id",
                        column: x => x.billing_id,
                        principalSchema: "app",
                        principalTable: "championship_billings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "expense_shares",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    is_paid = table.Column<bool>(type: "boolean", nullable: false),
                    split_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_shares", x => x.id);
                    table.ForeignKey(
                        name: "fk_expense_shares_expense_splits_split_id",
                        column: x => x.split_id,
                        principalSchema: "app",
                        principalTable: "expense_splits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_expense_shares_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_championship_billings_championship_id",
                schema: "app",
                table: "championship_billings",
                column: "championship_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_billings_club_id",
                schema: "app",
                table: "championship_billings",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_charge_overrides_billing_id",
                schema: "app",
                table: "charge_overrides",
                column: "billing_id");

            migrationBuilder.CreateIndex(
                name: "ix_charge_overrides_game_day_id_person_id",
                schema: "app",
                table: "charge_overrides",
                columns: new[] { "game_day_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_charge_overrides_person_id",
                schema: "app",
                table: "charge_overrides",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_shares_person_id",
                schema: "app",
                table: "expense_shares",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_shares_split_id_person_id",
                schema: "app",
                table: "expense_shares",
                columns: new[] { "split_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expense_splits_club_id",
                schema: "app",
                table: "expense_splits",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_game_prices_billing_id",
                schema: "app",
                table: "game_prices",
                column: "billing_id");

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_club_id_person_id",
                schema: "app",
                table: "ledger_entries",
                columns: new[] { "club_id", "person_id" });

            migrationBuilder.CreateIndex(
                name: "ix_ledger_entries_person_id",
                schema: "app",
                table: "ledger_entries",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "charge_overrides",
                schema: "app");

            migrationBuilder.DropTable(
                name: "expense_shares",
                schema: "app");

            migrationBuilder.DropTable(
                name: "game_prices",
                schema: "app");

            migrationBuilder.DropTable(
                name: "ledger_entries",
                schema: "app");

            migrationBuilder.DropTable(
                name: "expense_splits",
                schema: "app");

            migrationBuilder.DropTable(
                name: "championship_billings",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "left_on",
                schema: "app",
                table: "game_entries");
        }
    }
}
