using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlDashboardRepository(ProductionDbContext db, TimeProvider clock) : IDashboardRepository
{
    public async Task<decimal> GetTodayProductionAsync(CancellationToken token)
    {
        var today = StartOfDay(clock.GetUtcNow());
        var tomorrow = today.AddDays(1);
        return await db.Set<ProductionOrder>()
            .Where(o => o.Status == ProductionOrderStatus.Completed && o.ActualEnd >= today && o.ActualEnd < tomorrow)
            .SumAsync(o => o.CompletedQuantity, token);
    }

    public async Task<decimal> GetWeeklyOeeAsync(CancellationToken token)
    {
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        var shifts = await db.Set<ReportingShift>()
            .Where(s => s.StartsAt >= weekAgo && s.Oee.HasValue)
            .ToListAsync(token);
        if (shifts.Count == 0) return 0;
        return shifts.Average(s => s.Oee!.Value);
    }

    public async Task<int> GetPendingSalesOrderCountAsync(CancellationToken token) =>
        await db.Set<SalesOrder>()
            .CountAsync(o => o.Status == SalesOrderStatus.Confirmed || o.Status == SalesOrderStatus.PartiallyShipped, token);

    public async Task<int> GetPendingPurchaseOrderCountAsync(CancellationToken token) =>
        await db.Set<PurchaseOrder>()
            .CountAsync(o => o.Status == PurchaseOrderStatus.Approved, token);

    public async Task<int> GetActiveProductionOrderCountAsync(CancellationToken token) =>
        await db.Set<ProductionOrder>()
            .CountAsync(o => o.Status == ProductionOrderStatus.InProgress || o.Status == ProductionOrderStatus.Released, token);

    public async Task<int> GetLowStockItemCountAsync(CancellationToken token) =>
        await db.Set<StockBalance>()
            .Join(db.Set<Product>(), b => b.ProductId, p => p.Id, (b, p) => new { b, p })
            .CountAsync(x => x.p.MinStockLevel.HasValue && x.b.Quantity < x.p.MinStockLevel.Value, token);

    public async Task<(int Count, decimal Amount)> GetOverdueReceivablesAsync(CancellationToken token)
    {
        var now = clock.GetUtcNow();
        var overdue = await db.Set<CariTransaction>()
            .Where(t => t.DueDate.HasValue && t.DueDate < now && t.Debit > 0)
            .ToListAsync(token);
        return (overdue.Count, overdue.Sum(t => t.Debit));
    }

    public async Task<decimal> GetTotalBankBalanceAsync(CancellationToken token) =>
        await db.Set<BankAccount>().Where(b => b.IsActive && b.Currency == "TRY").SumAsync(b => b.Balance, token);

    public async Task<IReadOnlyList<DailyProductionStat>> GetDailyProductionAsync(int days, CancellationToken token)
    {
        var from = StartOfDay(clock.GetUtcNow()).AddDays(1 - days);
        var until = from.AddDays(days);
        var orders = await db.Set<ProductionOrder>()
            .Where(o => o.Status == ProductionOrderStatus.Completed && o.ActualEnd >= from && o.ActualEnd < until)
            .ToListAsync(token);

        return Enumerable.Range(0, days)
            .Select(i => DateOnly.FromDateTime(from.Date.AddDays(i)))
            .Select(date => new DailyProductionStat(date,
                orders.Where(o => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(o.ActualEnd!.Value, ShiftSchedulingService.TimeZone).Date) == date)
                    .Sum(o => o.CompletedQuantity)))
            .ToList();
    }

    public async Task<IReadOnlyList<OeeTrend>> GetOeeTrendAsync(int days, CancellationToken token)
    {
        var from = clock.GetUtcNow().AddDays(-days);
        var shifts = await db.Set<ReportingShift>()
            .Where(s => s.StartsAt >= from && s.Oee.HasValue)
            .OrderBy(s => s.StartsAt)
            .ToListAsync(token);

        return shifts
            .GroupBy(s => s.ShiftDate)
            .Select(g => new OeeTrend(g.Key, g.Average(s => s.Oee!.Value)))
            .ToList();
    }

    public async Task<IReadOnlyList<TopProduct>> GetTopProductsAsync(int count, CancellationToken token)
    {
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        return await db.Set<ProductionOrder>()
            .Where(o => o.Status == ProductionOrderStatus.Completed && o.ActualEnd >= weekAgo)
            .GroupBy(o => new { o.Product.Code, o.Product.Name })
            .Select(g => new { g.Key.Code, g.Key.Name, Quantity = g.Sum(o => o.CompletedQuantity) })
            .OrderByDescending(x => x.Quantity)
            .ThenBy(x => x.Code)
            .Take(count)
            .Select(x => new TopProduct(x.Code, x.Name, x.Quantity))
            .ToListAsync(token);
    }

    public async Task<IReadOnlyList<StockAlert>> GetStockAlertsAsync(CancellationToken token) =>
        await db.Set<StockBalance>()
            .Join(db.Set<Product>(), b => b.ProductId, p => p.Id, (b, p) => new { b, p })
            .Where(x => x.p.MinStockLevel.HasValue && x.b.Quantity < x.p.MinStockLevel.Value)
            .OrderBy(x => x.b.Quantity)
            .ThenBy(x => x.p.Code)
            .Select(x => new StockAlert(x.p.Code, x.p.Name, x.b.Quantity, x.p.MinStockLevel!.Value))
            .ToListAsync(token);

    private static DateTimeOffset StartOfDay(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, ShiftSchedulingService.TimeZone);
        return new DateTimeOffset(local.Date, local.Offset);
    }
}
