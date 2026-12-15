using UretimTakibi.Application;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class DashboardServiceTests
{
    [Fact]
    public async Task GetDashboard_aggregates_all_repository_data()
    {
        var repo = new StubDashboardRepository();
        var service = new DashboardService(repo);

        var data = await service.GetDashboardAsync(TestContext.Current.CancellationToken);

        Assert.Equal(100m, data.TodayProduction);
        Assert.Equal(85m, data.WeeklyOee);
        Assert.Equal(3, data.PendingSalesOrders);
        Assert.Equal(2, data.PendingPurchaseOrders);
        Assert.Equal(4, data.ActiveProductionOrders);
        Assert.Equal(1, data.LowStockItems);
        Assert.Equal(2, data.OverdueReceivables);
        Assert.Equal(5000m, data.OverdueReceivableAmount);
        Assert.Equal(570_000m, data.TotalBankBalance);
        Assert.Single(data.DailyProduction);
        Assert.Single(data.OeeTrend);
        Assert.Single(data.TopProducts);
        Assert.Single(data.StockAlerts);
    }

    [Fact]
    public async Task GetDashboard_empty_repository_returns_zeros()
    {
        var repo = new EmptyDashboardRepository();
        var service = new DashboardService(repo);

        var data = await service.GetDashboardAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0m, data.TodayProduction);
        Assert.Equal(0m, data.WeeklyOee);
        Assert.Empty(data.DailyProduction);
        Assert.Empty(data.StockAlerts);
    }
}

internal sealed class StubDashboardRepository : IDashboardRepository
{
    public Task<decimal> GetTodayProductionAsync(CancellationToken t) => Task.FromResult(100m);
    public Task<decimal> GetWeeklyOeeAsync(CancellationToken t) => Task.FromResult(85m);
    public Task<int> GetPendingSalesOrderCountAsync(CancellationToken t) => Task.FromResult(3);
    public Task<int> GetPendingPurchaseOrderCountAsync(CancellationToken t) => Task.FromResult(2);
    public Task<int> GetActiveProductionOrderCountAsync(CancellationToken t) => Task.FromResult(4);
    public Task<int> GetLowStockItemCountAsync(CancellationToken t) => Task.FromResult(1);
    public Task<(int Count, decimal Amount)> GetOverdueReceivablesAsync(CancellationToken t) => Task.FromResult((2, 5000m));
    public Task<decimal> GetTotalBankBalanceAsync(CancellationToken t) => Task.FromResult(570_000m);
    public Task<IReadOnlyList<DailyProductionStat>> GetDailyProductionAsync(int days, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<DailyProductionStat>>([new(DateOnly.FromDateTime(DateTime.Today), 100m)]);
    public Task<IReadOnlyList<OeeTrend>> GetOeeTrendAsync(int days, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<OeeTrend>>([new(DateOnly.FromDateTime(DateTime.Today), 85m)]);
    public Task<IReadOnlyList<TopProduct>> GetTopProductsAsync(int count, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<TopProduct>>([new("PRD-001", "Test Ürün", 50m)]);
    public Task<IReadOnlyList<StockAlert>> GetStockAlertsAsync(CancellationToken t) =>
        Task.FromResult<IReadOnlyList<StockAlert>>([new("PRD-002", "Az Stok Ürün", 5m, 20m)]);
}

internal sealed class EmptyDashboardRepository : IDashboardRepository
{
    public Task<decimal> GetTodayProductionAsync(CancellationToken t) => Task.FromResult(0m);
    public Task<decimal> GetWeeklyOeeAsync(CancellationToken t) => Task.FromResult(0m);
    public Task<int> GetPendingSalesOrderCountAsync(CancellationToken t) => Task.FromResult(0);
    public Task<int> GetPendingPurchaseOrderCountAsync(CancellationToken t) => Task.FromResult(0);
    public Task<int> GetActiveProductionOrderCountAsync(CancellationToken t) => Task.FromResult(0);
    public Task<int> GetLowStockItemCountAsync(CancellationToken t) => Task.FromResult(0);
    public Task<(int Count, decimal Amount)> GetOverdueReceivablesAsync(CancellationToken t) => Task.FromResult((0, 0m));
    public Task<decimal> GetTotalBankBalanceAsync(CancellationToken t) => Task.FromResult(0m);
    public Task<IReadOnlyList<DailyProductionStat>> GetDailyProductionAsync(int days, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<DailyProductionStat>>([]);
    public Task<IReadOnlyList<OeeTrend>> GetOeeTrendAsync(int days, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<OeeTrend>>([]);
    public Task<IReadOnlyList<TopProduct>> GetTopProductsAsync(int count, CancellationToken t) =>
        Task.FromResult<IReadOnlyList<TopProduct>>([]);
    public Task<IReadOnlyList<StockAlert>> GetStockAlertsAsync(CancellationToken t) =>
        Task.FromResult<IReadOnlyList<StockAlert>>([]);
}
