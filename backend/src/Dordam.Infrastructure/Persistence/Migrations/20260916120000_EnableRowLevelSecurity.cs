using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Closes Supabase's "rls_disabled_in_public" finding. Every public-schema table is reachable
    /// through Supabase's auto-generated PostgREST API by anyone holding the project's anon key,
    /// independent of how this app happens to connect. The backend connects as the table-owning
    /// Postgres role (BYPASSRLS), so enabling RLS here — with no policies — blocks only the unused
    /// anon/authenticated PostgREST roles and has no effect on the app itself.
    /// </remarks>
    public partial class EnableRowLevelSecurity : Migration
    {
        private static readonly string[] Tables =
        {
            "businesses",
            "owner_style_samples",
            "products",
            "conversations",
            "inquiry_contacts",
            "posts",
            "product_engagement_stats",
            "messages",
            "negotiations",
            "restock_notifications",
            "comments",
            "email_verification_tokens",
            "auto_sent_message_logs",
            "data_deletion_requests",
            "facebook_connect_handshakes",
            "meta_permission_usages",
            "pilot_interaction_metrics",
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
            {
                migrationBuilder.Sql($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY;");
            }

            migrationBuilder.Sql("ALTER TABLE \"__EFMigrationsHistory\" ENABLE ROW LEVEL SECURITY;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE \"__EFMigrationsHistory\" DISABLE ROW LEVEL SECURITY;");

            foreach (var table in Tables)
            {
                migrationBuilder.Sql($"ALTER TABLE \"{table}\" DISABLE ROW LEVEL SECURITY;");
            }
        }
    }
}
