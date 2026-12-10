using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ErpWorkOrderIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalOrderNumber",
                table: "WorkOrders",
                type: "nvarchar(28)",
                maxLength: 28,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_ExternalOrderNumber",
                table: "WorkOrders",
                column: "ExternalOrderNumber",
                unique: true,
                filter: "[ExternalOrderNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_ExternalOrderNumber",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ExternalOrderNumber",
                table: "WorkOrders");
        }
    }
}
