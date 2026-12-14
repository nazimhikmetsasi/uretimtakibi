using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlMrpRepository(ProductionDbContext db) : IMrpRepository
{
    public async Task<MrpRun?> GetRunAsync(Guid id, CancellationToken token) =>
        await db.Set<MrpRun>()
            .Include(r => r.Suggestions).ThenInclude(s => s.Product)
            .FirstOrDefaultAsync(r => r.Id == id, token);

    public async Task<IReadOnlyList<MrpRun>> ListRunsAsync(CancellationToken token) =>
        await db.Set<MrpRun>()
            .Include(r => r.Suggestions)
            .OrderByDescending(r => r.RunDate)
            .ToListAsync(token);

    public async Task AddRunAsync(MrpRun run, CancellationToken token) =>
        await db.Set<MrpRun>().AddAsync(run, token);

    public async Task<ProductionOrder?> GetProductionOrderAsync(Guid id, CancellationToken token) =>
        await db.Set<ProductionOrder>()
            .Include(o => o.Product)
            .Include(o => o.SalesOrder)
            .Include(o => o.BomHeader)
            .Include(o => o.Materials).ThenInclude(m => m.Component)
            .FirstOrDefaultAsync(o => o.Id == id, token);

    public async Task<IReadOnlyList<ProductionOrder>> ListProductionOrdersAsync(CancellationToken token) =>
        await db.Set<ProductionOrder>()
            .Include(o => o.Product)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(token);

    public async Task AddProductionOrderAsync(ProductionOrder order, CancellationToken token) =>
        await db.Set<ProductionOrder>().AddAsync(order, token);

    public async Task<int> GetNextProductionOrderSeqAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"PO-{date:yyyyMMdd}-";
        var last = await db.Set<ProductionOrder>()
            .Where(o => o.OrderNo.StartsWith(prefix))
            .OrderByDescending(o => o.OrderNo)
            .Select(o => o.OrderNo)
            .FirstOrDefaultAsync(token);
        if (last is null) return 1;
        return int.TryParse(last[prefix.Length..], out var n) ? n + 1 : 1;
    }

    public async Task<IReadOnlyList<CapacitySlot>> ListCapacitySlotsAsync(Guid? lineId, DateOnly from, DateOnly to, CancellationToken token) =>
        await db.Set<CapacitySlot>()
            .Include(s => s.Line)
            .Where(s => (!lineId.HasValue || s.LineId == lineId) && s.SlotDate >= from && s.SlotDate <= to)
            .OrderBy(s => s.SlotDate).ThenBy(s => s.LineId)
            .ToListAsync(token);

    public async Task<CapacitySlot?> GetCapacitySlotAsync(Guid lineId, DateOnly date, CancellationToken token) =>
        await db.Set<CapacitySlot>().FirstOrDefaultAsync(s => s.LineId == lineId && s.SlotDate == date, token);

    public async Task AddCapacitySlotAsync(CapacitySlot slot, CancellationToken token) =>
        await db.Set<CapacitySlot>().AddAsync(slot, token);

    public async Task<IReadOnlyList<SalesOrder>> GetConfirmedSalesOrdersAsync(CancellationToken token) =>
        await db.Set<SalesOrder>()
            .Include(o => o.Lines).ThenInclude(l => l.Product)
            .Where(o => o.Status == SalesOrderStatus.Confirmed || o.Status == SalesOrderStatus.InProduction)
            .ToListAsync(token);

    public async Task<BomHeader?> GetActiveBomAsync(Guid productId, DateTimeOffset asOf, CancellationToken token) =>
        await db.Set<BomHeader>()
            .Include(b => b.Lines).ThenInclude(l => l.Component)
            .Where(b => b.ProductId == productId && b.ValidFrom <= asOf && (b.ValidTo == null || b.ValidTo > asOf))
            .OrderByDescending(b => b.Version)
            .FirstOrDefaultAsync(token);

    public async Task<IReadOnlyList<ProductionLine>> ListLinesAsync(CancellationToken token) =>
        await db.Set<ProductionLine>().OrderBy(l => l.Code).ToListAsync(token);

    public Task SaveAsync(CancellationToken token) => db.SaveChangesAsync(token);
}
