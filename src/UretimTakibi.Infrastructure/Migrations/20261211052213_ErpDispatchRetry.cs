using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ErpDispatchRetry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "ErpProductionOutbox",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LastFailure",
                table: "ErpProductionOutbox",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LeaseId",
                table: "ErpProductionOutbox",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextAttemptAt",
                table: "ErpProductionOutbox",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ErpProductionOutbox_NextAttemptAt_QueuedAt",
                table: "ErpProductionOutbox",
                columns: new[] { "NextAttemptAt", "QueuedAt" },
                filter: "[SentAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ErpProductionOutbox_NextAttemptAt_QueuedAt",
                table: "ErpProductionOutbox");

            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "ErpProductionOutbox");

            migrationBuilder.DropColumn(
                name: "LastFailure",
                table: "ErpProductionOutbox");

            migrationBuilder.DropColumn(
                name: "LeaseId",
                table: "ErpProductionOutbox");

            migrationBuilder.DropColumn(
                name: "NextAttemptAt",
                table: "ErpProductionOutbox");
        }
    }
}
