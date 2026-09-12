using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGoogleSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash",
                table: "businesses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.AddColumn<string>(
                name: "GoogleId",
                table: "businesses",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEmailVerified",
                table: "businesses",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Grandfather every account that already exists at the moment this column is added —
            // ADD COLUMN's defaultValue only decides what NEW rows get from here on. Without this,
            // every seller who registered before email verification existed (Techmart included)
            // would retroactively read as unverified the instant enforcement lands in the next
            // task, for having done nothing wrong.
            migrationBuilder.Sql("UPDATE businesses SET \"IsEmailVerified\" = true;");

            migrationBuilder.CreateIndex(
                name: "IX_businesses_GoogleId",
                table: "businesses",
                column: "GoogleId",
                unique: true,
                filter: "\"GoogleId\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_businesses_GoogleId",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "GoogleId",
                table: "businesses");

            migrationBuilder.DropColumn(
                name: "IsEmailVerified",
                table: "businesses");

            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash",
                table: "businesses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }
    }
}
