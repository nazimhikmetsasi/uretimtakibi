using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddShipmentPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                schema: "erp",
                table: "Shipments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancelledBy",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchWarehouseLocation",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchWarehouseName",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchedBy",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlanRequestId",
                schema: "erp",
                table: "Shipments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PlannedFor",
                schema: "erp",
                table: "Shipments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecipientAddress",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(582)",
                maxLength: 582,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecipientName",
                schema: "erp",
                table: "Shipments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchProductCode",
                schema: "erp",
                table: "ShipmentLines",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DispatchProductName",
                schema: "erp",
                table: "ShipmentLines",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DispatchUnit",
                schema: "erp",
                table: "ShipmentLines",
                type: "int",
                nullable: true);

            // Freeze the current master data on previously dispatched shipments.
            migrationBuilder.Sql("""
                UPDATE shipment
                SET [DispatchedBy] = shipment.[CreatedBy],
                    [RecipientName] = company.[Title],
                    [RecipientAddress] = CONCAT_WS(N', ',
                        NULLIF(LTRIM(RTRIM(company.[Address])), N''),
                        NULLIF(LTRIM(RTRIM(company.[City])), N'')),
                    [DispatchWarehouseName] = warehouse.[Name],
                    [DispatchWarehouseLocation] = warehouse.[Location]
                FROM [erp].[Shipments] AS shipment
                JOIN [erp].[SalesOrders] AS salesOrder ON salesOrder.[Id] = shipment.[SalesOrderId]
                JOIN [erp].[Companies] AS company ON company.[Id] = salesOrder.[CustomerId]
                JOIN [erp].[Warehouses] AS warehouse ON warehouse.[Id] = shipment.[WarehouseId]
                WHERE shipment.[Status] = 2;

                UPDATE shipmentLine
                SET [DispatchProductCode] = product.[Code],
                    [DispatchProductName] = product.[Name],
                    [DispatchUnit] = product.[Unit]
                FROM [erp].[ShipmentLines] AS shipmentLine
                JOIN [erp].[Shipments] AS shipment ON shipment.[Id] = shipmentLine.[ShipmentId]
                JOIN [dbo].[Product] AS product ON product.[Id] = shipmentLine.[ProductId]
                WHERE shipment.[Status] = 2;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Shipments_PlanRequestId",
                schema: "erp",
                table: "Shipments",
                column: "PlanRequestId",
                unique: true,
                filter: "[PlanRequestId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Shipments_PlanRequestId",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "CancelledBy",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "DispatchWarehouseLocation",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "DispatchWarehouseName",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "DispatchedBy",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "PlanRequestId",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "PlannedFor",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "RecipientAddress",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "RecipientName",
                schema: "erp",
                table: "Shipments");

            migrationBuilder.DropColumn(
                name: "DispatchProductCode",
                schema: "erp",
                table: "ShipmentLines");

            migrationBuilder.DropColumn(
                name: "DispatchProductName",
                schema: "erp",
                table: "ShipmentLines");

            migrationBuilder.DropColumn(
                name: "DispatchUnit",
                schema: "erp",
                table: "ShipmentLines");
        }
    }
}
