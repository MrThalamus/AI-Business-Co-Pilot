using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAiUsageEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_usage_events",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Feature = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_usage_events", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_usage_events_BusinessId_Feature_OccurredAtUtc",
                table: "ai_usage_events",
                columns: new[] { "BusinessId", "Feature", "OccurredAtUtc" });

            // Same reasoning as 20260916120000_EnableRowLevelSecurity: closes Supabase's
            // "rls_disabled_in_public" finding for this new table. No policies, so this only
            // blocks the unused anon/authenticated PostgREST roles — the app connects as the
            // table-owning role (BYPASSRLS) and is unaffected.
            migrationBuilder.Sql("ALTER TABLE \"ai_usage_events\" ENABLE ROW LEVEL SECURITY;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_usage_events");
        }
    }
}
