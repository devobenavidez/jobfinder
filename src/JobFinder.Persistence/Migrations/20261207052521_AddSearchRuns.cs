using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobFinder.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSearchRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "job_postings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    external_id = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    normalized_apply_url = table.Column<string>(type: "text", nullable: false),
                    company_title_key = table.Column<string>(type: "text", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    data = table.Column<string>(type: "jsonb", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_job_postings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "profile_seen_groups",
                columns: table => new
                {
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_profile_seen_groups", x => new { x.profile_id, x.group_id });
                    table.ForeignKey(
                        name: "FK_profile_seen_groups_search_profiles_profile_id",
                        column: x => x.profile_id,
                        principalTable: "search_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "search_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    profile_version = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sources = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_search_runs", x => x.id);
                    table.ForeignKey(
                        name: "FK_search_runs_search_profile_versions_profile_id_profile_vers~",
                        columns: x => new { x.profile_id, x.profile_version },
                        principalTable: "search_profile_versions",
                        principalColumns: new[] { "profile_id", "number" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "source_responses",
                columns: table => new
                {
                    source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    query_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    postings = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_source_responses", x => new { x.source_id, x.query_hash });
                });

            migrationBuilder.CreateTable(
                name: "search_run_results",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    posting_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    score = table.Column<int>(type: "integer", nullable: false),
                    factors = table.Column<string>(type: "jsonb", nullable: false),
                    eligibility_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                    is_new = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_search_run_results", x => new { x.run_id, x.group_id });
                    table.ForeignKey(
                        name: "FK_search_run_results_search_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "search_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_job_postings_apply_url",
                table: "job_postings",
                column: "normalized_apply_url");

            migrationBuilder.CreateIndex(
                name: "ix_job_postings_company_title",
                table: "job_postings",
                column: "company_title_key");

            migrationBuilder.CreateIndex(
                name: "ix_job_postings_group",
                table: "job_postings",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_job_postings_source_confirmed",
                table: "job_postings",
                columns: new[] { "source_id", "last_confirmed_at" });

            migrationBuilder.CreateIndex(
                name: "ux_job_postings_source_external",
                table: "job_postings",
                columns: new[] { "source_id", "external_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_search_runs_profile_id_profile_version",
                table: "search_runs",
                columns: new[] { "profile_id", "profile_version" });

            migrationBuilder.CreateIndex(
                name: "ix_search_runs_profile_started",
                table: "search_runs",
                columns: new[] { "profile_id", "started_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "job_postings");

            migrationBuilder.DropTable(
                name: "profile_seen_groups");

            migrationBuilder.DropTable(
                name: "search_run_results");

            migrationBuilder.DropTable(
                name: "source_responses");

            migrationBuilder.DropTable(
                name: "search_runs");
        }
    }
}
