using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record DashboardData(
    decimal TodayProduction,
    decimal WeeklyOee,
    int PendingSalesOrders,
    int PendingPurchaseOrders,
    int ActiveProductionOrders,
    int LowStockItems,
    int OverdueReceivables,
    decimal OverdueReceivableAmount,
    decimal TotalBankBalance,
    IReadOnlyList<DailyProductionStat> DailyProduction,
    IReadOnlyList<OeeTrend> OeeTrend,
    IReadOnlyList<TopProduct> TopProducts,
    IReadOnlyList<StockAlert> StockAlerts);

public sealed record DailyProductionStat(DateOnly Date, decimal Quantity);
public sealed record OeeTrend(DateOnly Date, decimal Oee);
public sealed record TopProduct(string Code, string Name, decimal Quantity);
public sealed record StockAlert(string ProductCode, string ProductName, decimal CurrentStock, decimal MinStock);

public interface IDashboardRepository
{
    Task<decimal> GetTodayProductionAsync(CancellationToken token);
    Task<decimal> GetWeeklyOeeAsync(CancellationToken token);
    Task<int> GetPendingSalesOrderCountAsync(CancellationToken token);
    Task<int> GetPendingPurchaseOrderCountAsync(CancellationToken token);
    Task<int> GetActiveProductionOrderCountAsync(CancellationToken token);
    Task<int> GetLowStockItemCountAsync(CancellationToken token);
    Task<(int Count, decimal Amount)> GetOverdueReceivablesAsync(CancellationToken token);
    Task<decimal> GetTotalBankBalanceAsync(CancellationToken token);
    Task<IReadOnlyList<DailyProductionStat>> GetDailyProductionAsync(int days, CancellationToken token);
    Task<IReadOnlyList<OeeTrend>> GetOeeTrendAsync(int days, CancellationToken token);
    Task<IReadOnlyList<TopProduct>> GetTopProductsAsync(int count, CancellationToken token);
    Task<IReadOnlyList<StockAlert>> GetStockAlertsAsync(CancellationToken token);
}

public sealed class DashboardService(IDashboardRepository repo)
{
    public async Task<DashboardData> GetDashboardAsync(CancellationToken token = default)
    {
        var todayProd = await repo.GetTodayProductionAsync(token);
        var weeklyOee = await repo.GetWeeklyOeeAsync(token);
        var pendingSales = await repo.GetPendingSalesOrderCountAsync(token);
        var pendingPurchase = await repo.GetPendingPurchaseOrderCountAsync(token);
        var activeOrders = await repo.GetActiveProductionOrderCountAsync(token);
        var lowStock = await repo.GetLowStockItemCountAsync(token);
        var (overdueCount, overdueAmount) = await repo.GetOverdueReceivablesAsync(token);
        var bankBalance = await repo.GetTotalBankBalanceAsync(token);
        var dailyProd = await repo.GetDailyProductionAsync(7, token);
        var oeeTrend = await repo.GetOeeTrendAsync(7, token);
        var topProducts = await repo.GetTopProductsAsync(5, token);
        var stockAlerts = await repo.GetStockAlertsAsync(token);

        return new DashboardData(todayProd, weeklyOee, pendingSales, pendingPurchase,
            activeOrders, lowStock, overdueCount, overdueAmount, bankBalance,
            dailyProd, oeeTrend, topProducts, stockAlerts);
    }
}
