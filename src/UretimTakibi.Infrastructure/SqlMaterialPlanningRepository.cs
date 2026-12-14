using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlMaterialPlanningRepository(ProductionDbContext db) : IMaterialPlanningRepository
{
    public async Task<MrpInputs> ReadInputsAsync(DateOnly through, DateTimeOffset asOf, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        try
        {
            var end = through.ToDateTime(TimeOnly.MinValue);
            var orders = await (
                from order in db.Set<SalesOrder>()
                from line in order.Lines
                let due = order.RequestedDeliveryDate ?? order.OrderDate
                where (order.Status == SalesOrderStatus.Confirmed || order.Status == SalesOrderStatus.InProduction
                       || order.Status == SalesOrderStatus.PartiallyShipped)
                    && due.Date <= end && line.Quantity > line.ShippedQuantity
                let scheduled = db.WorkOrders.Where(workOrder => workOrder.SalesOrderLineId == line.Id
                    && workOrder.Inventory != null && workOrder.Inventory.ReservedAt != null && workOrder.Inventory.PostedAt == null)
                    .Select(workOrder => (decimal?)workOrder.TargetQuantity).FirstOrDefault() ?? 0m
                let quantity = line.Quantity - line.ShippedQuantity - scheduled
                where quantity > 0
                select new { line.ProductId, Due = due, Quantity = quantity })
                .ToListAsync(token);
            var demand = orders.Select(row => new MrpDemand(row.ProductId,
                DateOnly.FromDateTime(row.Due.Date), row.Quantity)).ToArray();

            var boms = db.Set<BomHeader>().Where(bom => bom.ValidFrom <= asOf && (bom.ValidTo == null || asOf < bom.ValidTo));
            var components = await boms.Where(bom => !boms.Any(other => other.ProductId == bom.ProductId && other.Version > bom.Version))
                .SelectMany(bom => bom.Lines.Select(line => new MrpComponent(bom.ProductId, line.ComponentId, line.Quantity)))
                .ToListAsync(token);
            var products = await db.Set<Product>().AsNoTracking().ToListAsync(token);
            var stock = await db.Set<StockBalance>().Where(row => row.Warehouse.IsActive && row.Quantity > row.ReservedQuantity)
                .GroupBy(row => row.ProductId).Select(group => new MrpStock(group.Key, group.Sum(row => row.Quantity - row.ReservedQuantity)))
                .ToListAsync(token);

            await transaction.CommitAsync(token);
            return new(demand, products, components, stock);
        }
        catch (SqlException error) when (error.Number == 1205)
        {
            throw new ProductionRuleException(ProductionError.Conflict,
                "Stok veya sipariş verisi aynı anda güncellendi. İhtiyacı yeniden hesaplayın.");
        }
    }

    public async Task<IReadOnlyList<Product>> ListRawMaterialsAsync(CancellationToken token) =>
        await db.Set<Product>().AsNoTracking().Where(product => product.Type == ProductType.RawMaterial)
            .OrderBy(product => product.Code).ToListAsync(token);

    public Task<Product?> GetRawMaterialAsync(Guid id, CancellationToken token) =>
        db.Set<Product>().SingleOrDefaultAsync(product => product.Id == id && product.Type == ProductType.RawMaterial, token);

    public async Task SaveAsync(CancellationToken token) => await db.SaveChangesAsync(token);
}
