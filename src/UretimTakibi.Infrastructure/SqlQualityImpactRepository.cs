using System.Data;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlQualityImpactRepository(ProductionDbContext database) : IQualityImpactRepository
{
    public async Task<QualityImpactSource?> FindAsync(Guid materialId, CancellationToken token)
    {
        await using var read = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var material = await database.MaterialLots.AsNoTracking().SingleOrDefaultAsync(lot => lot.Id == materialId, token);
        if (material is null)
            return null;

        var affectedLots = database.Set<PartLot>().Where(lot => lot.MaterialLotId == materialId);
        var affectedOrders = database.WorkOrders.AsNoTracking().Where(order => affectedLots.Any(lot => lot.WorkOrderId == order.Id));
        var orders = await affectedOrders.Include(order => order.Product)
            .Include(order => order.Inventory).ThenInclude(inventory => inventory!.Warehouse)
            .Include(order => order.PartLots.Where(lot => lot.MaterialLotId == materialId)).ThenInclude(lot => lot.Review)
            .Include(order => order.PartLots.Where(lot => lot.MaterialLotId == materialId)).ThenInclude(lot => lot.MaterialLot)
            .Include(order => order.PartLots.Where(lot => lot.MaterialLotId == materialId))
                .ThenInclude(lot => lot.Reports).ThenInclude(report => report.Revisions)
            .AsSplitQuery().ToListAsync(token);

        var shipments = await (from line in database.Set<ShipmentLine>().AsNoTracking()
                               join shipment in database.Set<Shipment>() on line.ShipmentId equals shipment.Id
                               where shipment.Status != ShipmentStatus.Cancelled
                                  && (line.PartLotId.HasValue
                                      ? affectedLots.Any(lot => lot.Id == line.PartLotId)
                                      : affectedOrders.Any(order => order.SalesOrderLineId == line.SalesOrderLineId))
                               orderby shipment.Status, shipment.ShipmentDate descending, shipment.ShipmentNo
                               select new QualityImpactShipment(shipment.Id, shipment.ShipmentNo, line.PartLotId,
                                   line.PartLot == null ? null : line.PartLot.Code, shipment.SalesOrder.OrderNo,
                                   shipment.RecipientName ?? shipment.SalesOrder.Customer.Title,
                                   shipment.DispatchWarehouseName ?? shipment.Warehouse.Name, shipment.Status, line.Quantity, shipment.PlannedFor,
                                   shipment.Status == ShipmentStatus.Shipped ? shipment.ShipmentDate : null)).ToListAsync(token);
        await read.CommitAsync(token);
        return new(material, orders, shipments);
    }
}
