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
                    key = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_posting_identities", x => x.key);
                });

            // Las ofertas ya guardadas conservan su grupo (JOB-009). Solo el hash de (fuente, id);
            // no copia ids en claro ni borra nada. Texto literal (migración congelada), igual a
            // PostingIdentity.KeySql, que JOB_011_identities_keep_no_posting_content compara con KeyOf
            // contra Postgres.
            migrationBuilder.Sql(
                "INSERT INTO posting_identities (key, group_id) " +
                "SELECT encode(sha256(convert_to(source_id || '|' || external_id, 'UTF8')), 'hex'), group_id " +
                "FROM job_postings ON CONFLICT DO NOTHING;");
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
