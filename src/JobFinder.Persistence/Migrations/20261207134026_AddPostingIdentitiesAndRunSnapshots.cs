using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobFinder.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostingIdentitiesAndRunSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "snapshot",
                table: "search_run_results",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.CreateTable(
                name: "posting_identities",
                columns: table => new
                {
                    source_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    external_id = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_posting_identities", x => new { x.source_id, x.external_id });
                });

            // Las ofertas ya guardadas conservan su grupo (JOB-009). Solo copia ids; no borra nada.
            migrationBuilder.Sql(
                "INSERT INTO posting_identities (source_id, external_id, group_id) " +
                "SELECT source_id, external_id, group_id FROM job_postings ON CONFLICT DO NOTHING;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "posting_identities");

            migrationBuilder.DropColumn(
                name: "snapshot",
                table: "search_run_results");
        }
    }
}
