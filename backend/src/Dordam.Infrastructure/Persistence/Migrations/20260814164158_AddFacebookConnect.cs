using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFacebookConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_businesses_FacebookPageId",
                table: "businesses");

            migrationBuilder.AddColumn<string>(
                name: "FacebookUserId",
                table: "businesses",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PageConnectedAtUtc",
                table: "businesses",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "facebook_connect_handshakes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uuid", nullable: false),
                    NonceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConsumedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EncryptedUserAccessToken = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    UserTokenExpiresAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FacebookUserId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facebook_connect_handshakes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_facebook_connect_handshakes_businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_businesses_FacebookPageId",
                table: "businesses",
                column: "FacebookPageId",
                unique: true,
                filter: "\"PageTokenIsValid\" = true");

            migrationBuilder.CreateIndex(
                name: "IX_facebook_connect_handshakes_BusinessId_NonceHash",
                table: "facebook_connect_handshakes",
                columns: new[] { "BusinessId", "NonceHash" });

            migrationBuilder.CreateIndex(
                name: "IX_facebook_connect_handshakes_ExpiresAtUtc",
                table: "facebook_connect_handshakes",
                column: "ExpiresAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "facebook_connect_handshakes");

            migrationBuilder.DropIndex(
                name: "IX_businesses_FacebookPageId",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "FacebookUserId",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "PageConnectedAtUtc",
                table: "businesses");

            migrationBuilder.CreateIndex(
                name: "IX_businesses_FacebookPageId",
                table: "businesses",
                column: "FacebookPageId");
        }
    }
}
