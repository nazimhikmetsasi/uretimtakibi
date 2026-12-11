using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.ErpSimulator.Migrations
{
    /// <inheritdoc />
    public partial class InitialErpReceipts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Receipts",
                columns: table => new
                {
                    ReportId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    ExternalOrderNumber = table.Column<string>(type: "TEXT", maxLength: 28, nullable: false),
                    PartLotCode = table.Column<string>(type: "TEXT", maxLength: 48, nullable: false),
                    MaterialLotCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ShiftCode = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ProducedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    GoodQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    ScrapQuantity = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Receipts", x => new { x.ReportId, x.Version });
                });

            migrationBuilder.CreateIndex(
                name: "IX_Receipts_ExternalOrderNumber",
                table: "Receipts",
                column: "ExternalOrderNumber");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Receipts");
        }
    }
}
