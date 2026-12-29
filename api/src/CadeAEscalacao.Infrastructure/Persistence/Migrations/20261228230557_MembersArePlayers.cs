using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembersArePlayers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                schema: "app",
                table: "club_members",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "OccasionalSubstitute");

            migrationBuilder.AddColumn<string>(
                name: "positions",
                schema: "app",
                table: "club_members",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "rating",
                schema: "app",
                table: "club_members",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "championship_coach_turns",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_coach_turns", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_coach_turns_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_coach_turns_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "club_former_members",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    positions = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_former_members", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_former_members_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_club_former_members_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_championship_coach_turns_championship_id_person_id",
                schema: "app",
                table: "championship_coach_turns",
                columns: new[] { "championship_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_coach_turns_person_id",
                schema: "app",
                table: "championship_coach_turns",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_former_members_club_id_person_id",
                schema: "app",
                table: "club_former_members",
                columns: new[] { "club_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_club_former_members_person_id",
                schema: "app",
                table: "club_former_members",
                column: "person_id");

            // O tipo, as posições e a nota saem do elenco de cada campeonato e passam para o membro do clube.
            // Com mais de um campeonato, vale o tipo de maior compromisso. Quem não estava em elenco nenhum fica suplente esporádico.
            const string Rank = "case p.kind when 'Regular' then 0 when 'FixedSubstitute' then 1 else 2 end";
            migrationBuilder.Sql($"""
                update app.club_members m set kind = s.kind, positions = s.positions, rating = s.rating
                from (
                    select distinct on (c.club_id, p.person_id) c.club_id, p.person_id, p.kind, p.positions, p.rating
                    from app.championship_players p join app.championships c on c.id = p.championship_id
                    order by c.club_id, p.person_id, {Rank}, p.id
                ) s
                where m.club_id = s.club_id and m.person_id = s.person_id;
                """);
            migrationBuilder.Sql($"""
                insert into app.club_former_members (id, person_id, kind, positions, rating, club_id)
                select distinct on (c.club_id, p.person_id) p.id, p.person_id, p.kind, p.positions, p.rating, c.club_id
                from app.championship_former_players p join app.championships c on c.id = p.championship_id
                where not exists (select 1 from app.club_members m where m.club_id = c.club_id and m.person_id = p.person_id)
                order by c.club_id, p.person_id, {Rank}, p.id;
                """);

            // A fila de quem escala continua na mesma ordem; mensalista que não estava nela entra no fim.
            migrationBuilder.Sql("""
                insert into app.championship_coach_turns (id, person_id, "order", championship_id)
                select gen_random_uuid(), m.person_id, row_number() over (partition by c.id order by p.rotation_order nulls last, m.id), c.id
                from app.championships c
                join app.club_members m on m.club_id = c.club_id and m.kind = 'Regular'
                left join app.championship_players p on p.championship_id = c.id and p.person_id = m.person_id;
                """);

            migrationBuilder.DropTable(
                name: "championship_former_players",
                schema: "app");

            migrationBuilder.DropTable(
                name: "championship_players",
                schema: "app");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "championship_former_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    positions = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_former_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_former_players_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_former_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "championship_players",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    positions = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: true),
                    rotation_order = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_championship_players", x => x.id);
                    table.ForeignKey(
                        name: "fk_championship_players_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_championship_players_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_championship_former_players_championship_id_person_id",
                schema: "app",
                table: "championship_former_players",
                columns: new[] { "championship_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_former_players_person_id",
                schema: "app",
                table: "championship_former_players",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_championship_players_championship_id_person_id",
                schema: "app",
                table: "championship_players",
                columns: new[] { "championship_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_championship_players_person_id",
                schema: "app",
                table: "championship_players",
                column: "person_id");

            migrationBuilder.Sql("""
                insert into app.championship_players (id, championship_id, kind, person_id, positions, rating, rotation_order)
                select gen_random_uuid(), c.id, m.kind, m.person_id, m.positions, m.rating, t."order"
                from app.championships c
                join app.club_members m on m.club_id = c.club_id
                left join app.championship_coach_turns t on t.championship_id = c.id and t.person_id = m.person_id;
                """);
            migrationBuilder.Sql("""
                insert into app.championship_former_players (id, championship_id, kind, person_id, positions, rating)
                select gen_random_uuid(), c.id, f.kind, f.person_id, f.positions, f.rating
                from app.championships c join app.club_former_members f on f.club_id = c.club_id;
                """);

            migrationBuilder.DropTable(
                name: "championship_coach_turns",
                schema: "app");

            migrationBuilder.DropTable(
                name: "club_former_members",
                schema: "app");

            migrationBuilder.DropColumn(
                name: "kind",
                schema: "app",
                table: "club_members");

            migrationBuilder.DropColumn(
                name: "positions",
                schema: "app",
                table: "club_members");

            migrationBuilder.DropColumn(
                name: "rating",
                schema: "app",
                table: "club_members");
        }
    }
}
