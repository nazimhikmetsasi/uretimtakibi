using System.Data;
using Microsoft.Data.SqlClient;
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

    public async Task<IReadOnlyList<WorkOrder>> ListProductionOrdersAsync(Guid orderId, CancellationToken token) =>
        await ProductionOrders().Where(order => order.SalesOrderLineId.HasValue
            && db.Set<SalesOrderLine>().Any(line => line.Id == order.SalesOrderLineId && line.SalesOrderId == orderId))
            .ToListAsync(token);

    public Task<bool> LockOrderAsync(Guid orderId, CancellationToken token) =>
        db.Database.SqlQuery<Guid>(
            $"""SELECT [Id] AS [Value] FROM [erp].[SalesOrders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}""")
            .AnyAsync(token);

    public Task<WorkOrder?> FindProductionOrderAsync(Guid orderLineId, CancellationToken token) =>
        ProductionOrders().SingleOrDefaultAsync(order => order.SalesOrderLineId == orderLineId, token);

    public async Task<IReadOnlyList<SalesProductionRoute>> ListProductionRoutesAsync(string actorId, CancellationToken token) =>
        await ProductionRoutes(actorId).ToListAsync(token);

    public async Task<SalesProductionRoute?> FindProductionRouteAsync(
        Guid lineId, Guid shiftId, string actorId, CancellationToken token)
    {
        if (!await ProductionLineLock.AcquireAsync(db, lineId, token))
            return null;

        return await ProductionRoutes(actorId, lineId, shiftId).SingleOrDefaultAsync(token);
    }

    public void AddProductionOrder(WorkOrder order) => db.WorkOrders.Add(order);

    private IQueryable<WorkOrder> ProductionOrders() =>
        db.WorkOrders.AsNoTracking()
            .Include(order => order.Inventory).ThenInclude(inventory => inventory!.Warehouse)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Reports).ThenInclude(report => report.Revisions)
            .Include(order => order.PartLots).ThenInclude(lot => lot.MaterialLot)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Review);

    private IQueryable<SalesProductionRoute> ProductionRoutes(string actorId, Guid? lineId = null, Guid? shiftId = null) =>
        from shift in db.Set<Shift>()
        join line in db.Set<ProductionLine>() on shift.LineId equals (Guid?)line.Id
        where shift.ClosedAt == null && (lineId == null || line.Id == lineId) && (shiftId == null || shift.Id == shiftId)
            && db.Set<Shift>().Any(assignmentShift => assignmentShift.LineId == line.Id
            && assignmentShift.Supervisors.Any(assignment => assignment.UserId == actorId))
        orderby line.Code, shift.Code, shift.Id
        select new SalesProductionRoute(line.Id, line.Code, shift.Id, shift.Code);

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

    public Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token) =>
        ShipmentDetails().SingleOrDefaultAsync(shipment => shipment.Id == id, token);

    public Task<Guid?> FindShipmentOrderIdAsync(Guid id, CancellationToken token) =>
        db.Set<Shipment>().Where(shipment => shipment.Id == id)
            .Select(shipment => (Guid?)shipment.SalesOrderId).SingleOrDefaultAsync(token);

    public Task<Shipment?> FindShipmentPlanAsync(Guid planRequestId, CancellationToken token) =>
        ShipmentDetails().SingleOrDefaultAsync(shipment => shipment.PlanRequestId == planRequestId, token);

    private IQueryable<Shipment> ShipmentDetails() =>
        db.Set<Shipment>().Include(shipment => shipment.SalesOrder).ThenInclude(order => order.Customer)
            .Include(shipment => shipment.Warehouse)
            .Include(shipment => shipment.Lines).ThenInclude(line => line.Product)
            .Include(shipment => shipment.Lines).ThenInclude(line => line.PartLot);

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

    public Task<bool> HasInvoiceForShipmentAsync(Guid shipmentId, CancellationToken token) =>
        db.Set<SalesInvoice>().AnyAsync(invoice => invoice.ShipmentId == shipmentId && invoice.Status != InvoiceStatus.Cancelled, token);

    public async Task<IReadOnlyList<(Guid ProductId, decimal Quantity)>> ListOrderInvoiceQuantitiesAsync(
        Guid orderId, CancellationToken token, bool approvedOnly = false)
    {
        var query = db.Set<SalesInvoice>().Where(invoice => invoice.SalesOrderId == orderId && invoice.Status != InvoiceStatus.Cancelled);
        if (approvedOnly)
            query = query.Where(invoice => invoice.Status == InvoiceStatus.Approved);
        var lines = await query.SelectMany(invoice => invoice.Lines)
            .Select(line => new { line.ProductId, line.Quantity }).ToListAsync(token);
        return lines.Select(line => (line.ProductId, line.Quantity)).ToList();
    }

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

    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        try
        {
            var result = await operation(token);
            await transaction.CommitAsync(token);
            return result;
        }
        catch (Exception error) when (error is SqlException { Number: 1205 }
            || error is DbUpdateException { InnerException: SqlException { Number: 1205 or 2601 or 2627 } })
        {
            db.ChangeTracker.Clear();
            throw new ProductionRuleException(ProductionError.Conflict, "Kayıt başka bir işlemle çakıştı. Bilgileri yenileyip tekrar deneyin.");
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task SaveAsync(CancellationToken token) => await db.SaveChangesAsync(token);
}
