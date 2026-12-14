using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkOrderInventoryLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RequiresInventoryControl",
                table: "WorkOrders",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "ReservedQuantity",
                schema: "erp",
                table: "StockBalances",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "erp",
                table: "StockBalances",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkOrderInventories",
                schema: "erp",
                columns: table => new
                {
                    WorkOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PostedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PostedProcessed = table.Column<long>(type: "bigint", nullable: false),
                    PostedGood = table.Column<long>(type: "bigint", nullable: false),
                    LaborCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MaterialCost = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FinishedUnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderInventories", x => x.WorkOrderId);
                    table.ForeignKey(
                        name: "FK_WorkOrderInventories_BomHeaders_BomId",
                        column: x => x.BomId,
                        principalSchema: "erp",
                        principalTable: "BomHeaders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderInventories_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "erp",
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderInventories_WorkOrders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "WorkOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkOrderMaterialReservations",
                schema: "erp",
                columns: table => new
                {
                    WorkOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuantityPerUnit = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    PlannedQuantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    PostedQuantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkOrderMaterialReservations", x => new { x.WorkOrderId, x.ProductId });
                    table.ForeignKey(
                        name: "FK_WorkOrderMaterialReservations_Product_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Product",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkOrderMaterialReservations_WorkOrderInventories_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalSchema: "erp",
                        principalTable: "WorkOrderInventories",
                        principalColumn: "WorkOrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderInventories_BomId",
                schema: "erp",
                table: "WorkOrderInventories",
                column: "BomId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderInventories_WarehouseId",
                schema: "erp",
                table: "WorkOrderInventories",
                column: "WarehouseId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrderMaterialReservations_ProductId",
                schema: "erp",
                table: "WorkOrderMaterialReservations",
                column: "ProductId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkOrderMaterialReservations",
                schema: "erp");

            migrationBuilder.DropTable(
                name: "WorkOrderInventories",
                schema: "erp");

            migrationBuilder.DropColumn(
                name: "RequiresInventoryControl",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "ReservedQuantity",
                schema: "erp",
                table: "StockBalances");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "erp",
                table: "StockBalances");
        }
    }
}
