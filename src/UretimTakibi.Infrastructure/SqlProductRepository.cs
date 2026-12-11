using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlProductRepository(ProductionDbContext database) : IProductRepository
{
    public async Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token)
    {
        var query = database.Set<Product>().AsNoTracking().AsQueryable();
        if (typeFilter is not null)
            query = query.Where(p => p.Type == typeFilter);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Code.Contains(search) || p.Name.Contains(search));
        return await query.OrderBy(p => p.Code).ToListAsync(token);
    }

    public Task<Product?> GetAsync(Guid id, CancellationToken token)
        => database.Set<Product>().SingleOrDefaultAsync(p => p.Id == id, token);

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => excludeId is null
            ? database.Set<Product>().AnyAsync(p => p.Code == code, token)
            : database.Set<Product>().AnyAsync(p => p.Code == code && p.Id != excludeId, token);

    public Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token)
        => excludeId is null
            ? database.Set<Product>().AnyAsync(p => p.Barcode == barcode, token)
            : database.Set<Product>().AnyAsync(p => p.Barcode == barcode && p.Id != excludeId, token);

    public async Task AddAsync(Product product, CancellationToken token)
        => await database.Set<Product>().AddAsync(product, token);

    public async Task AddBomAsync(BomHeader bom, CancellationToken token)
        => await database.Set<BomHeader>().AddAsync(bom, token);

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token)
        => database.Set<BomHeader>()
            .Include(b => b.Lines.OrderBy(l => l.SortOrder)).ThenInclude(l => l.Component)
            .SingleOrDefaultAsync(b => b.ProductId == productId && b.ValidTo == null, token);

    public async Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token)
        => await database.Set<BomHeader>()
            .Include(b => b.Lines.OrderBy(l => l.SortOrder)).ThenInclude(l => l.Component)
            .Where(b => b.ProductId == productId)
            .OrderByDescending(b => b.Version)
            .AsNoTracking()
            .ToListAsync(token);

    public Task SaveAsync(CancellationToken token)
        => database.SaveChangesAsync(token);
}
