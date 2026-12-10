using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ShiftPlansAndDowntime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "LineId",
                table: "Shift",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TemplateId",
                table: "Shift",
                type: "uniqueidentifier",
                nullable: true);

            // Identify legacy shifts only where their work orders point to a single line.
            migrationBuilder.Sql(
                """
                UPDATE [s] SET [LineId] = [known].[LineId]
                FROM [dbo].[Shift] AS [s]
                CROSS APPLY (
                    SELECT TOP (1) [w].[LineId]
                    FROM [dbo].[WorkOrders] AS [w]
                    WHERE [w].[ShiftId] = [s].[Id]
                ) AS [known]
                WHERE NOT EXISTS (
                    SELECT 1 FROM [dbo].[WorkOrders] AS [other]
                    WHERE [other].[ShiftId] = [s].[Id] AND [other].[LineId] <> [known].[LineId]
                );
                """);

            migrationBuilder.CreateTable(
                name: "LineDowntimes",
                columns: table => new
                {
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Cause = table.Column<int>(type: "int", nullable: false),
                    Detail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RecordedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EntryReason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EndedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LineDowntimes", x => new { x.LineId, x.Id });
                    table.CheckConstraint("CK_LineDowntimes_Window", "([EndedAt] IS NULL AND [EndedBy] IS NULL AND [EntryReason] IS NULL) OR ([EndedAt] IS NOT NULL AND [EndedAt] > [StartedAt] AND [EndedBy] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_LineDowntimes_ProductionLine_LineId",
                        column: x => x.LineId,
                        principalTable: "ProductionLine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ShiftPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftPlans", x => x.Id);
                    table.CheckConstraint("CK_ShiftPlans_Window", "[EndsAt] > [StartsAt] AND [Version] > 0");
                    table.ForeignKey(
                        name: "FK_ShiftPlans_Shift_ShiftId",
                        column: x => x.ShiftId,
                        principalTable: "Shift",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ShiftTemplates",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    StartsAtLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftTemplates", x => x.Id);
                    table.CheckConstraint("CK_ShiftTemplates_Duration", "[DurationMinutes] > 0 AND [DurationMinutes] <= 1440");
                    table.ForeignKey(
                        name: "FK_ShiftTemplates_ProductionLine_LineId",
                        column: x => x.LineId,
                        principalTable: "ProductionLine",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ShiftPlanBreaks",
                columns: table => new
                {
                    FromMinute = table.Column<int>(type: "int", nullable: false),
                    ShiftPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToMinute = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftPlanBreaks", x => new { x.ShiftPlanId, x.FromMinute });
                    table.CheckConstraint("CK_ShiftPlanBreaks_Window", "[FromMinute] >= 0 AND [ToMinute] > [FromMinute] AND [ToMinute] <= 1440");
                    table.ForeignKey(
                        name: "FK_ShiftPlanBreaks_ShiftPlans_ShiftPlanId",
                        column: x => x.ShiftPlanId,
                        principalTable: "ShiftPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ShiftTemplateBreaks",
                columns: table => new
                {
                    FromMinute = table.Column<int>(type: "int", nullable: false),
                    ShiftTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToMinute = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShiftTemplateBreaks", x => new { x.ShiftTemplateId, x.FromMinute });
                    table.CheckConstraint("CK_ShiftTemplateBreaks_Window", "[FromMinute] >= 0 AND [ToMinute] > [FromMinute] AND [ToMinute] <= 1440");
                    table.ForeignKey(
                        name: "FK_ShiftTemplateBreaks_ShiftTemplates_ShiftTemplateId",
                        column: x => x.ShiftTemplateId,
                        principalTable: "ShiftTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Shift_LineId",
                table: "Shift",
                column: "LineId");

            migrationBuilder.CreateIndex(
                name: "IX_Shift_TemplateId",
                table: "Shift",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_LineDowntimes_LineId",
                table: "LineDowntimes",
                column: "LineId",
                unique: true,
                filter: "[EndedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LineDowntimes_LineId_StartedAt",
                table: "LineDowntimes",
                columns: new[] { "LineId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ShiftPlans_ShiftId_Version",
                table: "ShiftPlans",
                columns: new[] { "ShiftId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShiftTemplates_LineId",
                table: "ShiftTemplates",
                column: "LineId");

            migrationBuilder.AddForeignKey(
                name: "FK_Shift_ProductionLine_LineId",
                table: "Shift",
                column: "LineId",
                principalTable: "ProductionLine",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Shift_ShiftTemplates_TemplateId",
                table: "Shift",
                column: "TemplateId",
                principalTable: "ShiftTemplates",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Shift_ProductionLine_LineId",
                table: "Shift");

            migrationBuilder.DropForeignKey(
                name: "FK_Shift_ShiftTemplates_TemplateId",
                table: "Shift");

            migrationBuilder.DropTable(
                name: "LineDowntimes");

            migrationBuilder.DropTable(
                name: "ShiftPlanBreaks");

            migrationBuilder.DropTable(
                name: "ShiftTemplateBreaks");

            migrationBuilder.DropTable(
                name: "ShiftPlans");

            migrationBuilder.DropTable(
                name: "ShiftTemplates");

            migrationBuilder.DropIndex(
                name: "IX_Shift_LineId",
                table: "Shift");

            migrationBuilder.DropIndex(
                name: "IX_Shift_TemplateId",
                table: "Shift");

            migrationBuilder.DropColumn(
                name: "LineId",
                table: "Shift");

            migrationBuilder.DropColumn(
                name: "TemplateId",
                table: "Shift");
        }
    }
}
