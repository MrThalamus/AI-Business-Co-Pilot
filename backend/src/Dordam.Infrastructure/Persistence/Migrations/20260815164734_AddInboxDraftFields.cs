using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInboxDraftFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_messages_BusinessId_ExternalMessageId",
                table: "messages");

            migrationBuilder.AddColumn<double>(
                name: "DraftConfidence",
                table: "conversations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DraftGeneratedAtUtc",
                table: "conversations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DraftPromptVersion",
                table: "conversations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuggestedReply",
                table: "conversations",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_messages_ExternalMessageId",
                table: "messages",
                column: "ExternalMessageId",
                unique: true,
                filter: "\"ExternalMessageId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_messages_ExternalMessageId",
                table: "messages");

            migrationBuilder.DropColumn(
                name: "DraftConfidence",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DraftGeneratedAtUtc",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "DraftPromptVersion",
                table: "conversations");

            migrationBuilder.DropColumn(
                name: "SuggestedReply",
                table: "conversations");

            migrationBuilder.CreateIndex(
                name: "IX_messages_BusinessId_ExternalMessageId",
                table: "messages",
                columns: new[] { "BusinessId", "ExternalMessageId" });
        }
    }
}
