using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PowerBiReporting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReportingShifts",
                columns: table => new
                {
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ShiftCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ShiftDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PlanVersion = table.Column<int>(type: "int", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RefreshStartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PlannedSeconds = table.Column<decimal>(type: "decimal(19,7)", precision: 19, scale: 7, nullable: false),
                    RunSeconds = table.Column<decimal>(type: "decimal(19,7)", precision: 19, scale: 7, nullable: false),
                    DowntimeSeconds = table.Column<decimal>(type: "decimal(19,7)", precision: 19, scale: 7, nullable: false),
                    GoodQuantity = table.Column<long>(type: "bigint", nullable: false),
                    ScrapQuantity = table.Column<long>(type: "bigint", nullable: false),
                    Availability = table.Column<decimal>(type: "decimal(38,12)", precision: 38, scale: 12, nullable: true),
                    Performance = table.Column<decimal>(type: "decimal(38,12)", precision: 38, scale: 12, nullable: true),
                    Quality = table.Column<decimal>(type: "decimal(38,12)", precision: 38, scale: 12, nullable: true),
                    PieceQuality = table.Column<decimal>(type: "decimal(38,12)", precision: 38, scale: 12, nullable: true),
                    Oee = table.Column<decimal>(type: "decimal(38,12)", precision: 38, scale: 12, nullable: true),
                    HasIssues = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportingShifts", x => x.ShiftId);
                });

            migrationBuilder.CreateTable(
                name: "ReportingDowntimes",
                columns: table => new
                {
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cause = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StopCount = table.Column<int>(type: "int", nullable: false),
                    ShiftSeconds = table.Column<decimal>(type: "decimal(19,7)", precision: 19, scale: 7, nullable: false),
                    LostSeconds = table.Column<decimal>(type: "decimal(19,7)", precision: 19, scale: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportingDowntimes", x => new { x.ShiftId, x.Cause });
                    table.ForeignKey(
                        name: "FK_ReportingDowntimes_ReportingShifts_ShiftId",
                        column: x => x.ShiftId,
                        principalTable: "ReportingShifts",
                        principalColumn: "ShiftId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportingLotQuality",
                columns: table => new
                {
                    ShiftId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotCode = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    OrderNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    State = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    GoodQuantity = table.Column<long>(type: "bigint", nullable: false),
                    ScrapQuantity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportingLotQuality", x => new { x.ShiftId, x.LotCode });
                    table.ForeignKey(
                        name: "FK_ReportingLotQuality_ReportingShifts_ShiftId",
                        column: x => x.ShiftId,
                        principalTable: "ReportingShifts",
                        principalColumn: "ShiftId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(
                """
                EXEC(N'CREATE SCHEMA [reporting] AUTHORIZATION [dbo]');
                EXEC(N'
                    CREATE VIEW [reporting].[ShiftOee] AS
                    SELECT [ShiftId], [LineId], [LineCode], [ShiftCode], [ShiftDate], [PlanVersion],
                        [StartsAt], [EndsAt], [ClosedAt], [CalculatedAt], [RefreshStartedAt],
                        [PlannedSeconds], [RunSeconds], [DowntimeSeconds], [GoodQuantity], [ScrapQuantity],
                        [Availability], [Performance], [Quality], [PieceQuality], [Oee], [HasIssues]
                    FROM [dbo].[ReportingShifts];');
                EXEC(N'
                    CREATE VIEW [reporting].[ShiftDowntimeByCause] AS
                    SELECT stop.[ShiftId], stop.[Cause], stop.[StopCount], stop.[ShiftSeconds], stop.[LostSeconds],
                        shift.[RefreshStartedAt]
                    FROM [dbo].[ReportingDowntimes] AS stop
                    INNER JOIN [dbo].[ReportingShifts] AS shift ON shift.[ShiftId] = stop.[ShiftId];');
                EXEC(N'
                    CREATE VIEW [reporting].[ShiftLotQuality] AS
                    SELECT lot.[ShiftId], lot.[LotCode], lot.[OrderNumber], lot.[State] AS [QualityState],
                        lot.[GoodQuantity], lot.[ScrapQuantity], shift.[RefreshStartedAt]
                    FROM [dbo].[ReportingLotQuality] AS lot
                    INNER JOIN [dbo].[ReportingShifts] AS shift ON shift.[ShiftId] = lot.[ShiftId];');
                CREATE ROLE [reporting_reader] AUTHORIZATION [dbo];
                GRANT SELECT ON OBJECT::[reporting].[ShiftOee] TO [reporting_reader];
                GRANT SELECT ON OBJECT::[reporting].[ShiftDowntimeByCause] TO [reporting_reader];
                GRANT SELECT ON OBJECT::[reporting].[ShiftLotQuality] TO [reporting_reader];
                DENY INSERT, UPDATE, DELETE ON SCHEMA::[reporting] TO [reporting_reader];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP VIEW [reporting].[ShiftLotQuality];
                DROP VIEW [reporting].[ShiftDowntimeByCause];
                DROP VIEW [reporting].[ShiftOee];
                DROP ROLE [reporting_reader];
                DROP SCHEMA [reporting];
                """);


            migrationBuilder.DropTable(
                name: "ReportingDowntimes");

            migrationBuilder.DropTable(
                name: "ReportingLotQuality");

            migrationBuilder.DropTable(
                name: "ReportingShifts");
        }
    }
}
