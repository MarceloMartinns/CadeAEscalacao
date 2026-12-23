using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CadeAEscalacao.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ResenhaBetsRecordes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "club_records",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_records_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "topics",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_activity_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topics", x => x.id);
                    table.ForeignKey(
                        name: "fk_topics_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_topics_people_author_id",
                        column: x => x.author_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "wagers",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    club_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    friendly_id = table.Column<Guid>(type: "uuid", nullable: true),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: true),
                    season_id = table.Column<Guid>(type: "uuid", nullable: true),
                    outcome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    picked_person_id = table.Column<Guid>(type: "uuid", nullable: true),
                    amount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wagers", x => x.id);
                    table.ForeignKey(
                        name: "fk_wagers_championships_championship_id",
                        column: x => x.championship_id,
                        principalSchema: "app",
                        principalTable: "championships",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_wagers_clubs_club_id",
                        column: x => x.club_id,
                        principalSchema: "app",
                        principalTable: "clubs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_wagers_friendlies_friendly_id",
                        column: x => x.friendly_id,
                        principalSchema: "app",
                        principalTable: "friendlies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_wagers_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "club_record_marks",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    value = table.Column<int>(type: "integer", nullable: false),
                    championship_id = table.Column<Guid>(type: "uuid", nullable: true),
                    season_id = table.Column<Guid>(type: "uuid", nullable: true),
                    date = table.Column<DateOnly>(type: "date", nullable: true),
                    record_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_club_record_marks", x => x.id);
                    table.ForeignKey(
                        name: "fk_club_record_marks_club_records_record_id",
                        column: x => x.record_id,
                        principalSchema: "app",
                        principalTable: "club_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_club_record_marks_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "topic_comments",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_topic_comments_people_author_id",
                        column: x => x.author_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_comments_topics_topic_id",
                        column: x => x.topic_id,
                        principalSchema: "app",
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "topic_likes",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    comment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_likes", x => x.id);
                    table.ForeignKey(
                        name: "fk_topic_likes_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_likes_topics_topic_id",
                        column: x => x.topic_id,
                        principalSchema: "app",
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "topic_options",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    order = table.Column<int>(type: "integer", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_options", x => x.id);
                    table.ForeignKey(
                        name: "fk_topic_options_topics_topic_id",
                        column: x => x.topic_id,
                        principalSchema: "app",
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "topic_votes",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_id = table.Column<Guid>(type: "uuid", nullable: false),
                    option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    topic_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_topic_votes", x => x.id);
                    table.ForeignKey(
                        name: "fk_topic_votes_people_person_id",
                        column: x => x.person_id,
                        principalSchema: "app",
                        principalTable: "people",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_topic_votes_topics_topic_id",
                        column: x => x.topic_id,
                        principalSchema: "app",
                        principalTable: "topics",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_club_record_marks_person_id",
                schema: "app",
                table: "club_record_marks",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_record_marks_record_id",
                schema: "app",
                table: "club_record_marks",
                column: "record_id");

            migrationBuilder.CreateIndex(
                name: "ix_club_records_club_id",
                schema: "app",
                table: "club_records",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_comments_author_id",
                schema: "app",
                table: "topic_comments",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_comments_topic_id",
                schema: "app",
                table: "topic_comments",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_likes_person_id",
                schema: "app",
                table: "topic_likes",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_likes_topic_id_person_id_comment_id",
                schema: "app",
                table: "topic_likes",
                columns: new[] { "topic_id", "person_id", "comment_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_topic_options_topic_id",
                schema: "app",
                table: "topic_options",
                column: "topic_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_votes_person_id",
                schema: "app",
                table: "topic_votes",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_topic_votes_topic_id_person_id",
                schema: "app",
                table: "topic_votes",
                columns: new[] { "topic_id", "person_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_topics_author_id",
                schema: "app",
                table: "topics",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_topics_club_id",
                schema: "app",
                table: "topics",
                column: "club_id");

            migrationBuilder.CreateIndex(
                name: "ix_wagers_championship_id",
                schema: "app",
                table: "wagers",
                column: "championship_id");

            migrationBuilder.CreateIndex(
                name: "ix_wagers_club_id_person_id_friendly_id_season_id",
                schema: "app",
                table: "wagers",
                columns: new[] { "club_id", "person_id", "friendly_id", "season_id" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_wagers_friendly_id",
                schema: "app",
                table: "wagers",
                column: "friendly_id");

            migrationBuilder.CreateIndex(
                name: "ix_wagers_person_id",
                schema: "app",
                table: "wagers",
                column: "person_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "club_record_marks",
                schema: "app");

            migrationBuilder.DropTable(
                name: "topic_comments",
                schema: "app");

            migrationBuilder.DropTable(
                name: "topic_likes",
                schema: "app");

            migrationBuilder.DropTable(
                name: "topic_options",
                schema: "app");

            migrationBuilder.DropTable(
                name: "topic_votes",
                schema: "app");

            migrationBuilder.DropTable(
                name: "wagers",
                schema: "app");

            migrationBuilder.DropTable(
                name: "club_records",
                schema: "app");

            migrationBuilder.DropTable(
                name: "topics",
                schema: "app");
        }
    }
}
