using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkShipmentToPartLot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PartLotId",
                schema: "erp",
                table: "ShipmentLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShipmentLines_PartLotId",
                schema: "erp",
                table: "ShipmentLines",
                column: "PartLotId");

            migrationBuilder.AddForeignKey(
                name: "FK_ShipmentLines_PartLot_PartLotId",
                schema: "erp",
                table: "ShipmentLines",
                column: "PartLotId",
                principalTable: "PartLot",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ShipmentLines_PartLot_PartLotId",
                schema: "erp",
                table: "ShipmentLines");

            migrationBuilder.DropIndex(
                name: "IX_ShipmentLines_PartLotId",
                schema: "erp",
                table: "ShipmentLines");

            migrationBuilder.DropColumn(
                name: "PartLotId",
                schema: "erp",
                table: "ShipmentLines");
        }
    }
}
