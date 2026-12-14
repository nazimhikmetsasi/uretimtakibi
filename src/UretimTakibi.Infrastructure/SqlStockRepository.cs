using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlStockRepository(ProductionDbContext db) : IStockRepository
{
    public async Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? search, bool activeOnly, CancellationToken token)
    {
        var query = db.Set<Warehouse>().AsNoTracking().AsQueryable();
        if (activeOnly) query = query.Where(w => w.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(w => w.Code.Contains(search) || w.Name.Contains(search));
        return await query.OrderBy(w => w.Code).ToListAsync(token);
    }

    public async Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        await db.Set<Warehouse>().FindAsync([id], token);

    public async Task<bool> WarehouseCodeExistsAsync(string code, Guid? excludeId, CancellationToken token) =>
        await db.Set<Warehouse>().AnyAsync(w => w.Code == code && (excludeId == null || w.Id != excludeId), token);

    public async Task AddWarehouseAsync(Warehouse warehouse, CancellationToken token) =>
        await db.Set<Warehouse>().AddAsync(warehouse, token);

    public async Task AddMovementAsync(StockMovement movement, CancellationToken token) =>
        await db.Set<StockMovement>().AddAsync(movement, token);

    public async Task<IReadOnlyList<StockMovement>> ListMovementsAsync(Guid? warehouseId, Guid? productId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken token)
    {
        var query = db.Set<StockMovement>().AsNoTracking()
            .Include(m => m.Warehouse)
            .Include(m => m.Product)
            .AsQueryable();
        if (warehouseId.HasValue) query = query.Where(m => m.WarehouseId == warehouseId.Value);
        if (productId.HasValue) query = query.Where(m => m.ProductId == productId.Value);
        if (from.HasValue) query = query.Where(m => m.MovementDate >= from.Value);
        if (to.HasValue) query = query.Where(m => m.MovementDate <= to.Value);
        return await query.OrderByDescending(m => m.MovementDate).ToListAsync(token);
    }

    public async Task<StockBalance?> GetBalanceAsync(Guid warehouseId, Guid productId, CancellationToken token) =>
        await db.Set<StockBalance>().FirstOrDefaultAsync(b => b.WarehouseId == warehouseId && b.ProductId == productId, token);

    public async Task<IReadOnlyList<StockBalance>> GetBalancesAsync(Guid? warehouseId, Guid? productId, bool belowMinOnly, CancellationToken token)
    {
        var query = db.Set<StockBalance>().AsNoTracking()
            .Include(b => b.Warehouse)
            .Include(b => b.Product)
            .AsQueryable();
        if (warehouseId.HasValue) query = query.Where(b => b.WarehouseId == warehouseId.Value);
        if (productId.HasValue) query = query.Where(b => b.ProductId == productId.Value);
        if (belowMinOnly)
            query = query.Where(b => b.Product.MinStockLevel != null && b.Quantity - b.ReservedQuantity < b.Product.MinStockLevel);
        return await query.OrderBy(b => b.Warehouse.Code).ThenBy(b => b.Product.Code).ToListAsync(token);
    }

    public async Task AddBalanceAsync(StockBalance balance, CancellationToken token) =>
        await db.Set<StockBalance>().AddAsync(balance, token);

    public async Task AddPendingAsync(PendingStockMovement pending, CancellationToken token) =>
        await db.Set<PendingStockMovement>().AddAsync(pending, token);

    public async Task<PendingStockMovement?> GetPendingAsync(Guid id, CancellationToken token) =>
        await db.Set<PendingStockMovement>()
            .Include(p => p.Warehouse)
            .Include(p => p.Product)
            .FirstOrDefaultAsync(p => p.Id == id, token);

    public async Task<IReadOnlyList<PendingStockMovement>> ListPendingAsync(PendingMovementStatus? status, CancellationToken token)
    {
        var query = db.Set<PendingStockMovement>().AsNoTracking()
            .Include(p => p.Warehouse)
            .Include(p => p.Product)
            .AsQueryable();
        if (status.HasValue) query = query.Where(p => p.Status == status.Value);
        return await query.OrderByDescending(p => p.CreatedAt).ToListAsync(token);
    }

    public async Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        await db.Set<Product>().FindAsync([id], token);

    public async Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token) =>
        await db.Set<BomHeader>()
            .Include(b => b.Lines.OrderBy(l => l.SortOrder))
                .ThenInclude(l => l.Component)
            .FirstOrDefaultAsync(b => b.ProductId == productId && b.ValidTo == null, token);

    public async Task SaveAsync(CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
        }
        catch (Exception error) when (StockWriteConflict.IsConcurrent(error))
        {
            db.ChangeTracker.Clear();
            throw new ProductionRuleException(ProductionError.Conflict, "Stok başka bir işlemle değişti. Bakiyeyi yenileyip tekrar deneyin.");
        }
    }
}
