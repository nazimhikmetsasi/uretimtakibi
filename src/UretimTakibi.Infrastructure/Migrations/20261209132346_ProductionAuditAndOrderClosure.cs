using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ProductionAuditAndOrderClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ActivityVersion",
                table: "WorkOrders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ClosedBy",
                table: "WorkOrders",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntryReason",
                table: "ProductionReports",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProductionRevisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    PreviousGood = table.Column<int>(type: "int", nullable: false),
                    PreviousScrap = table.Column<int>(type: "int", nullable: false),
                    Good = table.Column<int>(type: "int", nullable: false),
                    Scrap = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductionRevisions", x => x.Id);
                    table.CheckConstraint("CK_ProductionRevisions_Quantities", "[Good] >= 0 AND [Scrap] >= 0 AND ([Good] > 0 OR [Scrap] > 0) AND [Version] > 0");
                    table.ForeignKey(
                        name: "FK_ProductionRevisions_ProductionReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "ProductionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ShiftSupervisors",
                columns: table => new
                {
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftSupervisors", x => new { x.ShiftId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ShiftSupervisors_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ShiftSupervisors_Shift_ShiftId",
                        column: x => x.ShiftId,
                        principalTable: "Shift",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductionRevisions_ReportId_RequestId",
                table: "ProductionRevisions",
                columns: new[] { "ReportId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductionRevisions_ReportId_Version",
                table: "ProductionRevisions",
                columns: new[] { "ReportId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShiftSupervisors_UserId",
                table: "ShiftSupervisors",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductionRevisions");

            migrationBuilder.DropTable(
                name: "ShiftSupervisors");

            migrationBuilder.DropColumn(
                name: "ActivityVersion",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ClosedBy",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "EntryReason",
                table: "ProductionReports");
        }
    }
}
