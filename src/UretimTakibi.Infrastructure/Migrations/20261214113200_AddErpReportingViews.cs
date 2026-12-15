using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UretimTakibi.Infrastructure.Migrations
{
    public partial class AddErpReportingViews : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_SalesOrderSummary] AS
                SELECT
                    so.Id AS SalesOrderId,
                    so.OrderNo,
                    c.Title AS CustomerName,
                    so.OrderDate,
                    so.RequestedDeliveryDate,
                    so.Status,
                    COUNT(sol.Id) AS LineCount,
                    SUM(sol.Quantity * sol.UnitPrice * (1 - sol.DiscountRate)) AS NetAmount,
                    SUM(sol.Quantity * sol.UnitPrice * (1 - sol.DiscountRate) * (1 + sol.VatRate)) AS GrossAmount,
                    SUM(sol.ShippedQuantity) AS TotalShipped
                FROM [erp].[SalesOrders] so
                JOIN [erp].[Companies] c ON c.Id = so.CustomerId
                JOIN [erp].[SalesOrderLines] sol ON sol.SalesOrderId = so.Id
                GROUP BY so.Id, so.OrderNo, c.Title, so.OrderDate, so.RequestedDeliveryDate, so.Status;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_PurchaseOrderSummary] AS
                SELECT
                    po.Id AS PurchaseOrderId,
                    po.OrderNo,
                    c.Title AS SupplierName,
                    po.OrderDate,
                    po.Status,
                    COUNT(pol.Id) AS LineCount,
                    SUM(pol.Quantity * pol.UnitPrice) AS NetAmount,
                    SUM(pol.Quantity * pol.UnitPrice * (1 + pol.VatRate)) AS GrossAmount,
                    SUM(pol.ReceivedQuantity) AS TotalReceived
                FROM [erp].[PurchaseOrders] po
                JOIN [erp].[Companies] c ON c.Id = po.SupplierId
                JOIN [erp].[PurchaseOrderLines] pol ON pol.PurchaseOrderId = po.Id
                GROUP BY po.Id, po.OrderNo, c.Title, po.OrderDate, po.Status;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_StockStatus] AS
                SELECT
                    p.Code AS ProductCode,
                    p.Name AS ProductName,
                    p.Type AS ProductType,
                    w.Code AS WarehouseCode,
                    w.Name AS WarehouseName,
                    sb.Quantity,
                    sb.UnitCost,
                    sb.Quantity * sb.UnitCost AS TotalValue,
                    p.MinStockLevel,
                    CASE WHEN p.MinStockLevel IS NOT NULL AND sb.Quantity < p.MinStockLevel THEN 1 ELSE 0 END AS IsBelowMinimum
                FROM [erp].[StockBalances] sb
                JOIN [Product] p ON p.Id = sb.ProductId
                JOIN [erp].[Warehouses] w ON w.Id = sb.WarehouseId;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_CariBalance] AS
                SELECT
                    c.Code AS CompanyCode,
                    c.Title AS CompanyName,
                    c.Type AS CompanyType,
                    c.City,
                    ca.DebitTotal,
                    ca.CreditTotal,
                    ca.DebitTotal - ca.CreditTotal AS Balance
                FROM [erp].[CariAccounts] ca
                JOIN [erp].[Companies] c ON c.Id = ca.CompanyId;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_ProductionOrderSummary] AS
                SELECT
                    po.OrderNo,
                    p.Code AS ProductCode,
                    p.Name AS ProductName,
                    po.Status,
                    po.PlannedQuantity,
                    po.CompletedQuantity,
                    po.PlannedStart,
                    po.PlannedEnd,
                    po.ActualStart,
                    po.ActualEnd,
                    CASE WHEN po.PlannedQuantity > 0
                         THEN CAST(po.CompletedQuantity AS FLOAT) / CAST(po.PlannedQuantity AS FLOAT) * 100
                         ELSE 0 END AS CompletionPercent
                FROM [erp].[ProductionOrders] po
                JOIN [Product] p ON p.Id = po.ProductId;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_BankSummary] AS
                SELECT
                    ba.Code AS AccountCode,
                    ba.BankName,
                    ba.BranchName,
                    ba.Currency,
                    ba.Balance,
                    ba.IsActive,
                    (SELECT COUNT(*) FROM [erp].[BankTransactions] bt WHERE bt.BankAccountId = ba.Id) AS TransactionCount,
                    (SELECT SUM(CASE WHEN bt.Type = 1 THEN bt.Amount ELSE 0 END) FROM [erp].[BankTransactions] bt WHERE bt.BankAccountId = ba.Id) AS TotalDeposits,
                    (SELECT SUM(CASE WHEN bt.Type = 2 THEN bt.Amount ELSE 0 END) FROM [erp].[BankTransactions] bt WHERE bt.BankAccountId = ba.Id) AS TotalWithdrawals
                FROM [erp].[BankAccounts] ba;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW [reporting].[vw_OverdueReceivables] AS
                SELECT
                    c.Code AS CompanyCode,
                    c.Title AS CompanyName,
                    ct.Description,
                    ct.Debit AS Amount,
                    ct.DueDate,
                    DATEDIFF(DAY, ct.DueDate, GETUTCDATE()) AS OverdueDays
                FROM [erp].[CariTransactions] ct
                JOIN [erp].[CariAccounts] ca ON ca.Id = ct.AccountId
                JOIN [erp].[Companies] c ON c.Id = ca.CompanyId
                WHERE ct.DueDate IS NOT NULL AND ct.DueDate < GETUTCDATE() AND ct.Debit > 0;
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_OverdueReceivables];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_BankSummary];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_ProductionOrderSummary];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_CariBalance];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_StockStatus];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_PurchaseOrderSummary];");
            migrationBuilder.Sql("DROP VIEW IF EXISTS [reporting].[vw_SalesOrderSummary];");
        }
    }
}
