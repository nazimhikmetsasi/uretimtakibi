using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlPurchasingRepository(ProductionDbContext db) : IPurchasingRepository
{
    public async Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(PurchaseOrderStatus? status, Guid? supplierId, CancellationToken token)
    {
        var q = db.Set<PurchaseOrder>().Include(o => o.Supplier).Include(o => o.Lines).AsQueryable();
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (supplierId.HasValue) q = q.Where(o => o.SupplierId == supplierId.Value);
        return await q.OrderByDescending(o => o.OrderDate).ToListAsync(token);
    }

    public async Task<PurchaseOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        await db.Set<PurchaseOrder>()
            .Include(o => o.Supplier)
            .Include(o => o.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == id, token);

    public async Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        await db.Set<PurchaseOrder>().AnyAsync(o => o.OrderNo == orderNo, token);

    public async Task AddOrderAsync(PurchaseOrder order, CancellationToken token) =>
        await db.Set<PurchaseOrder>().AddAsync(order, token);

    public async Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"SA-{date:yyyyMMdd}-";
        var count = await db.Set<PurchaseOrder>().CountAsync(o => o.OrderNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken token)
    {
        var q = db.Set<GoodsReceipt>().Include(r => r.PurchaseOrder).Include(r => r.Warehouse).Include(r => r.Lines).AsQueryable();
        if (orderId.HasValue) q = q.Where(r => r.PurchaseOrderId == orderId.Value);
        return await q.OrderByDescending(r => r.ReceiptDate).ToListAsync(token);
    }

    public async Task<GoodsReceipt?> GetReceiptAsync(Guid id, CancellationToken token) =>
        await db.Set<GoodsReceipt>()
            .Include(r => r.PurchaseOrder)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(r => r.Id == id, token);

    public async Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token) =>
        await db.Set<GoodsReceipt>().AddAsync(receipt, token);

    public async Task<int> GetNextReceiptSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"MK-{date:yyyyMMdd}-";
        var count = await db.Set<GoodsReceipt>().CountAsync(r => r.ReceiptNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<bool> OrderHasReceiptsAsync(Guid orderId, CancellationToken token) =>
        await db.Set<GoodsReceipt>().AnyAsync(r => r.PurchaseOrderId == orderId, token);

    public async Task<IReadOnlyList<PurchaseInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        var q = db.Set<PurchaseInvoice>().Include(i => i.Supplier).Include(i => i.Lines).AsQueryable();
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        return await q.OrderByDescending(i => i.InvoiceDate).ToListAsync(token);
    }

    public async Task<PurchaseInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        await db.Set<PurchaseInvoice>()
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(i => i.Id == id, token);

    public async Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        await db.Set<PurchaseInvoice>().AnyAsync(i => i.InvoiceNo == invoiceNo, token);

    public async Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token) =>
        await db.Set<PurchaseInvoice>().AddAsync(invoice, token);

    public async Task<Company?> GetSupplierAsync(Guid id, CancellationToken token) =>
        await db.Set<Company>().Include(c => c.Account).FirstOrDefaultAsync(c => c.Id == id, token);

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        db.Set<Product>().FirstOrDefaultAsync(p => p.Id == id, token);

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        db.Set<Warehouse>().FirstOrDefaultAsync(w => w.Id == id, token);

    public async Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        await db.Set<CariAccount>().FirstOrDefaultAsync(a => a.CompanyId == companyId, token);

    public async Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token) =>
        await db.Set<CariTransaction>().AddAsync(transaction, token);

    public Task SaveAsync(CancellationToken token) => db.SaveChangesAsync(token);
}
