using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobFinder.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHiddenBlockedClosed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "closed_at",
                table: "job_postings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "closed_by",
                table: "job_postings",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expires_at",
                table: "job_postings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "blocked_companies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    company_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blocked_companies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "hidden_groups",
                columns: table => new
                {
                    group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hidden_groups", x => x.group_id);
                });

            migrationBuilder.CreateTable(
                name: "source_status_passes",
                columns: table => new
                {
                    source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    last_started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_source_status_passes", x => x.source_id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_blocked_companies_key",
                table: "blocked_companies",
                column: "company_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blocked_companies");

            migrationBuilder.DropTable(
                name: "hidden_groups");

            migrationBuilder.DropTable(
                name: "source_status_passes");

            migrationBuilder.DropColumn(
                name: "closed_at",
                table: "job_postings");

            migrationBuilder.DropColumn(
                name: "closed_by",
                table: "job_postings");

            migrationBuilder.DropColumn(
                name: "expires_at",
                table: "job_postings");
        }
    }
}
