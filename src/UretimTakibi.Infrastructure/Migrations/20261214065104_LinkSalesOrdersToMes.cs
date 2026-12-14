using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkSalesOrdersToMes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SalesOrderLineId",
                table: "WorkOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_SalesOrderLineId",
                table: "WorkOrders",
                column: "SalesOrderLineId",
                unique: true,
                filter: "[SalesOrderLineId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_SalesOrderLines_SalesOrderLineId",
                table: "WorkOrders",
                column: "SalesOrderLineId",
                principalSchema: "erp",
                principalTable: "SalesOrderLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_SalesOrderLines_SalesOrderLineId",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_SalesOrderLineId",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "SalesOrderLineId",
                table: "WorkOrders");
        }
    }
}
