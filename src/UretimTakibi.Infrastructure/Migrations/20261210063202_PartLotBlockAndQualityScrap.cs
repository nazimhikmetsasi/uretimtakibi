using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PartLotBlockAndQualityScrap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductionRevisions_Quantities",
                table: "ProductionRevisions");

            migrationBuilder.AddColumn<int>(
                name: "AdditionalQualityScrap",
                table: "ProductionRevisions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DirectBlockReason",
                table: "PartLot",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DirectBlockedAt",
                table: "PartLot",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DirectBlockedBy",
                table: "PartLot",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductionRevisions_Quantities",
                table: "ProductionRevisions",
                sql: "[Good] >= 0 AND [Scrap] >= 0 AND ([Good] > 0 OR [Scrap] > 0) AND [Version] > 0 AND [AdditionalQualityScrap] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PartLot_DirectBlock",
                table: "PartLot",
                sql: "([DirectBlockedAt] IS NULL AND [DirectBlockedBy] IS NULL AND [DirectBlockReason] IS NULL) OR ([DirectBlockedAt] IS NOT NULL AND [DirectBlockedBy] IS NOT NULL AND [DirectBlockReason] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductionRevisions_Quantities",
                table: "ProductionRevisions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PartLot_DirectBlock",
                table: "PartLot");

            migrationBuilder.DropColumn(
                name: "AdditionalQualityScrap",
                table: "ProductionRevisions");

            migrationBuilder.DropColumn(
                name: "DirectBlockReason",
                table: "PartLot");

            migrationBuilder.DropColumn(
                name: "DirectBlockedAt",
                table: "PartLot");

            migrationBuilder.DropColumn(
                name: "DirectBlockedBy",
                table: "PartLot");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductionRevisions_Quantities",
                table: "ProductionRevisions",
                sql: "[Good] >= 0 AND [Scrap] >= 0 AND ([Good] > 0 OR [Scrap] > 0) AND [Version] > 0");
        }
    }
}
