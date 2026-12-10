using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class MaterialLotQualityReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BlockReason",
                table: "MaterialLots",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlockedBy",
                table: "MaterialLots",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PartLotReviews",
                columns: table => new
                {
                    PartLotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QueuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartLotReviews", x => x.PartLotId);
                    table.CheckConstraint("CK_PartLotReviews_Decision", "([Decision] IS NULL AND [DecidedAt] IS NULL AND [DecidedBy] IS NULL AND [DecisionReason] IS NULL) OR ([Decision] IS NOT NULL AND [Decision] IN (1, 2) AND [DecidedAt] IS NOT NULL AND [DecidedBy] IS NOT NULL AND [DecisionReason] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PartLotReviews_PartLot_PartLotId",
                        column: x => x.PartLotId,
                        principalTable: "PartLot",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PartLotReviews");

            migrationBuilder.DropColumn(
                name: "BlockReason",
                table: "MaterialLots");

            migrationBuilder.DropColumn(
                name: "BlockedBy",
                table: "MaterialLots");
        }
    }
}
