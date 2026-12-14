
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace UretimTakibi.Infrastructure.Migrations;

[DbContext(typeof(ProductionDbContext))]
[Migration("20261214142000_ErpReportingViews")]
public sealed class ErpReportingViews : Migration
{
    private static readonly string[] ViewNames =
        ["ErpSales", "ErpPurchasing", "ErpStock", "ErpProduction", "ErpCariBalance", "ErpBankBalance"];

    private const string UnitLabel = """
        CASE p.[Unit] WHEN 1 THEN N'Adet' WHEN 2 THEN N'kg' WHEN 3 THEN N'm' ELSE N'Belirsiz' END
        """;

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Older demo rows stored OEE as a percentage and have no shift plan version.
        migrationBuilder.Sql("""
            UPDATE [dbo].[ReportingShifts] SET [Oee] = [Oee] / 100.0
            WHERE [PlanVersion] = 0 AND [ShiftCode] = N'V1' AND [Oee] > 1;
            """);

        AddView(migrationBuilder, "ErpSales", $"""
            SELECT o.[OrderNo], l.[SortOrder] + 1 AS [LineNo], c.[Title] AS [Customer],
                p.[Code] AS [ProductCode], {UnitLabel} AS [Unit],
                CAST(SWITCHOFFSET(o.[OrderDate], '+03:00') AS date) AS [OrderDate],
                CASE o.[Status]
                    WHEN 1 THEN N'Teklif' WHEN 2 THEN N'Onaylandı' WHEN 3 THEN N'Üretimde'
                    WHEN 4 THEN N'Kısmi sevk' WHEN 5 THEN N'Sevk edildi' WHEN 6 THEN N'Faturalandı'
                    WHEN 7 THEN N'İptal' ELSE N'Belirsiz' END AS [Status],
                l.[Quantity], l.[ShippedQuantity],
                CAST(CASE WHEN o.[Status] IN (2, 3, 4) AND l.[Quantity] > l.[ShippedQuantity]
                          THEN l.[Quantity] - l.[ShippedQuantity] ELSE 0 END AS decimal(19, 6)) AS [OpenQuantity]
            FROM [erp].[SalesOrders] o
            JOIN [erp].[SalesOrderLines] l ON l.[SalesOrderId] = o.[Id]
            JOIN [erp].[Companies] c ON c.[Id] = o.[CustomerId]
            JOIN [dbo].[Product] p ON p.[Id] = l.[ProductId]
            """);

        AddView(migrationBuilder, "ErpPurchasing", $"""
            SELECT o.[OrderNo], l.[SortOrder] + 1 AS [LineNo], c.[Title] AS [Supplier],
                p.[Code] AS [ProductCode], {UnitLabel} AS [Unit],
                CAST(SWITCHOFFSET(o.[OrderDate], '+03:00') AS date) AS [OrderDate],
                CASE o.[Status]
                    WHEN 1 THEN N'Taslak' WHEN 2 THEN N'Onaylandı' WHEN 3 THEN N'Kısmi kabul'
                    WHEN 4 THEN N'Tamamlandı' WHEN 5 THEN N'İptal' ELSE N'Belirsiz' END AS [Status],
                l.[Quantity], l.[ReceivedQuantity],
                CAST(CASE WHEN o.[Status] IN (2, 3) AND l.[Quantity] > l.[ReceivedQuantity]
                          THEN l.[Quantity] - l.[ReceivedQuantity] ELSE 0 END AS decimal(19, 6)) AS [OpenQuantity]
            FROM [erp].[PurchaseOrders] o
            JOIN [erp].[PurchaseOrderLines] l ON l.[PurchaseOrderId] = o.[Id]
            JOIN [erp].[Companies] c ON c.[Id] = o.[SupplierId]
            JOIN [dbo].[Product] p ON p.[Id] = l.[ProductId]
            """);

        AddView(migrationBuilder, "ErpStock", $"""
            SELECT w.[Code] AS [WarehouseCode], p.[Code] AS [ProductCode], p.[Name] AS [ProductName],
                {UnitLabel} AS [Unit], b.[Quantity], b.[ReservedQuantity],
                CAST(b.[Quantity] - b.[ReservedQuantity] AS decimal(19, 6)) AS [AvailableQuantity]
            FROM [erp].[StockBalances] b
            JOIN [erp].[Warehouses] w ON w.[Id] = b.[WarehouseId]
            JOIN [dbo].[Product] p ON p.[Id] = b.[ProductId]
            """);

        AddView(migrationBuilder, "ErpProduction", $"""
            SELECT o.[OrderNo], p.[Code] AS [ProductCode], {UnitLabel} AS [Unit],
                CAST(SWITCHOFFSET(o.[PlannedEnd], '+03:00') AS date) AS [PlannedEndDate],
                CASE o.[Status]
                    WHEN 1 THEN N'Planlandı' WHEN 2 THEN N'Yayınlandı' WHEN 3 THEN N'Üretimde'
                    WHEN 4 THEN N'Tamamlandı' WHEN 5 THEN N'İptal' ELSE N'Belirsiz' END AS [Status],
                o.[PlannedQuantity], o.[CompletedQuantity]
            FROM [erp].[ProductionOrders] o
            JOIN [dbo].[Product] p ON p.[Id] = o.[ProductId]
            """);

        AddView(migrationBuilder, "ErpCariBalance", """
            SELECT c.[Code] AS [CompanyCode], c.[Title] AS [Company], a.[DebitTotal], a.[CreditTotal],
                CAST(a.[DebitTotal] - a.[CreditTotal] AS decimal(19, 4)) AS [NetBalance]
            FROM [erp].[CariAccounts] a
            JOIN [erp].[Companies] c ON c.[Id] = a.[CompanyId]
            """);

        AddView(migrationBuilder, "ErpBankBalance", """
            SELECT [Code] AS [BankCode], [BankName], COALESCE([Currency], N'Belirsiz') AS [Currency], [Balance]
            FROM [erp].[BankAccounts]
            WHERE [IsActive] = 1
            """);

        migrationBuilder.Sql("IF DATABASE_PRINCIPAL_ID(N'reporting_erp_reader') IS NULL CREATE ROLE [reporting_erp_reader] AUTHORIZATION [dbo];");
        foreach (var view in ViewNames)
            migrationBuilder.Sql($"GRANT SELECT ON OBJECT::[reporting].[{view}] TO [reporting_erp_reader];");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var view in ViewNames)
            migrationBuilder.Sql($"DROP VIEW [reporting].[{view}];");

        // Keep the dedicated role and its members if an administrator has already assigned it.
        migrationBuilder.Sql("""
            IF NOT EXISTS (SELECT 1 FROM sys.database_role_members WHERE role_principal_id = DATABASE_PRINCIPAL_ID(N'reporting_erp_reader'))
                DROP ROLE [reporting_erp_reader];
            """);
    }

    private static void AddView(MigrationBuilder migrationBuilder, string view, string query) =>
        migrationBuilder.Sql($"EXEC(N'CREATE VIEW [reporting].[{view}] AS {query.Replace("'", "''")};');");
}
