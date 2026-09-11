using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPilotInteractionMetrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pilot_interaction_metrics",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    Channel = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ConfidenceScore = table.Column<double>(type: "double precision", nullable: true),
                    ResponseLatencyMs = table.Column<int>(type: "integer", nullable: true),
                    NegotiationOutcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pilot_interaction_metrics", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pilot_interaction_metrics_BusinessId_OccurredAtUtc",
                table: "pilot_interaction_metrics",
                columns: new[] { "BusinessId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_pilot_interaction_metrics_OccurredAtUtc",
                table: "pilot_interaction_metrics",
                column: "OccurredAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pilot_interaction_metrics");
        }
    }
}
