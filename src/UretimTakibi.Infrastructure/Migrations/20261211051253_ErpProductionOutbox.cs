using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ErpProductionOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ErpProductionOutbox",
                columns: table => new
                {
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    ExternalOrderNumber = table.Column<string>(type: "nvarchar(28)", maxLength: 28, nullable: false),
                    PartLotCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    MaterialLotCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ShiftCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ProducedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GoodQuantity = table.Column<int>(type: "int", nullable: false),
                    ScrapQuantity = table.Column<int>(type: "int", nullable: false),
                    QueuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ErpProductionOutbox", x => new { x.ReportId, x.Version });
                    table.CheckConstraint("CK_ErpProductionOutbox_Snapshot", "[Version] >= 0 AND [GoodQuantity] >= 0 AND [ScrapQuantity] >= 0 AND ([GoodQuantity] > 0 OR [ScrapQuantity] > 0)");
                    table.ForeignKey(
                        name: "FK_ErpProductionOutbox_ProductionReports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "ProductionReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // The receiver applies full snapshots, so existing ERP reports only need their latest version.
            migrationBuilder.Sql(
                """
                EXEC(N'
                INSERT INTO [dbo].[ErpProductionOutbox]
                    ([ReportId], [Version], [ExternalOrderNumber], [PartLotCode], [MaterialLotCode], [ShiftCode],
                     [ProducedAt], [GoodQuantity], [ScrapQuantity], [QueuedAt])
                SELECT report.[Id], COALESCE(totals.[Version], 0), orders.[ExternalOrderNumber],
                    lot.[Code], material.[Code], shift.[Code], report.[ProducedAt],
                    COALESCE(latest.[Good], report.[GoodQuantity]) - COALESCE(totals.[QualityScrap], 0),
                    COALESCE(latest.[Scrap], report.[ScrapQuantity]) + COALESCE(totals.[QualityScrap], 0),
                    TODATETIMEOFFSET(SYSUTCDATETIME(), 0)
                FROM [dbo].[ProductionReports] AS report
                INNER JOIN [dbo].[WorkOrders] AS orders ON orders.[Id] = report.[WorkOrderId]
                INNER JOIN [dbo].[PartLot] AS lot ON lot.[Id] = report.[PartLotId]
                INNER JOIN [dbo].[MaterialLots] AS material ON material.[Id] = lot.[MaterialLotId]
                INNER JOIN [dbo].[Shift] AS shift ON shift.[Id] = report.[ShiftId]
                OUTER APPLY (
                    SELECT TOP (1) revision.[Good], revision.[Scrap]
                    FROM [dbo].[ProductionRevisions] AS revision
                    WHERE revision.[ReportId] = report.[Id] AND revision.[AdditionalQualityScrap] = 0
                    ORDER BY revision.[Version] DESC
                ) AS latest
                CROSS APPLY (
                    SELECT MAX(revision.[Version]) AS [Version], SUM(revision.[AdditionalQualityScrap]) AS [QualityScrap]
                    FROM [dbo].[ProductionRevisions] AS revision
                    WHERE revision.[ReportId] = report.[Id]
                ) AS totals
                WHERE orders.[ExternalOrderNumber] IS NOT NULL;');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ErpProductionOutbox");
        }
    }
}
