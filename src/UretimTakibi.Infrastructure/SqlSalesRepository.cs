using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlSalesRepository(ProductionDbContext db) : ISalesRepository
{
    public async Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(SalesOrderStatus? status, Guid? customerId, CancellationToken token)
    {
        var query = db.Set<SalesOrder>().Include(o => o.Customer).Include(o => o.Lines).ThenInclude(l => l.Product).AsQueryable();
        if (status.HasValue) query = query.Where(o => o.Status == status.Value);
        if (customerId.HasValue) query = query.Where(o => o.CustomerId == customerId.Value);
        return await query.OrderByDescending(o => o.OrderDate).ToListAsync(token);
    }

    public async Task<SalesOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        await db.Set<SalesOrder>().Include(o => o.Customer).Include(o => o.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == id, token);

    public async Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        await db.Set<SalesOrder>().AnyAsync(o => o.OrderNo == orderNo, token);

    public async Task AddOrderAsync(SalesOrder order, CancellationToken token) => await db.Set<SalesOrder>().AddAsync(order, token);

    public async Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"SO-{date:yyyyMMdd}-";
        var count = await db.Set<SalesOrder>().CountAsync(o => o.OrderNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<IReadOnlyList<Shipment>> ListShipmentsAsync(Guid? orderId, CancellationToken token)
    {
        var query = db.Set<Shipment>().Include(s => s.SalesOrder).Include(s => s.Warehouse).Include(s => s.Lines).ThenInclude(l => l.Product).AsQueryable();
        if (orderId.HasValue) query = query.Where(s => s.SalesOrderId == orderId.Value);
        return await query.OrderByDescending(s => s.ShipmentDate).ToListAsync(token);
    }

    public async Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token) =>
        await db.Set<Shipment>().Include(s => s.SalesOrder).Include(s => s.Warehouse).Include(s => s.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(s => s.Id == id, token);

    public async Task AddShipmentAsync(Shipment shipment, CancellationToken token) => await db.Set<Shipment>().AddAsync(shipment, token);

    public async Task<int> GetNextShipmentSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"SH-{date:yyyyMMdd}-";
        var count = await db.Set<Shipment>().CountAsync(s => s.ShipmentNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        var query = db.Set<SalesInvoice>().Include(i => i.Customer).Include(i => i.Lines).ThenInclude(l => l.Product).AsQueryable();
        if (status.HasValue) query = query.Where(i => i.Status == status.Value);
        return await query.OrderByDescending(i => i.InvoiceDate).ToListAsync(token);
    }

    public async Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        await db.Set<SalesInvoice>().Include(i => i.Customer).Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(i => i.Id == id, token);

    public async Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        await db.Set<SalesInvoice>().AnyAsync(i => i.InvoiceNo == invoiceNo, token);

    public async Task AddInvoiceAsync(SalesInvoice invoice, CancellationToken token) => await db.Set<SalesInvoice>().AddAsync(invoice, token);

    public async Task<Company?> GetCustomerAsync(Guid id, CancellationToken token) =>
        await db.Set<Company>().FirstOrDefaultAsync(c => c.Id == id, token);

    public async Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        await db.Set<Product>().FirstOrDefaultAsync(p => p.Id == id, token);

    public async Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        await db.Set<Warehouse>().FirstOrDefaultAsync(w => w.Id == id, token);

    public async Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        await db.Set<CariAccount>().Include(c => c.Company).FirstOrDefaultAsync(c => c.CompanyId == companyId, token);

    public async Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token) =>
        await db.Set<CariTransaction>().AddAsync(transaction, token);

    public async Task SaveAsync(CancellationToken token) => await db.SaveChangesAsync(token);
}
