using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dordam.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanTierToBusiness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlanTier",
                table: "businesses",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PlanTier",
                table: "businesses");
        }
    }
}
