using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public interface IQualityImpactRepository
{
    Task<QualityImpactSource?> FindAsync(Guid materialId, CancellationToken token);
}

public sealed record QualityImpactSource(MaterialLot Material, IReadOnlyList<WorkOrder> Orders,
    IReadOnlyList<QualityImpactShipment> Shipments);

public sealed record QualityImpactShipment(Guid ShipmentId, string ShipmentNumber, Guid? PartLotId,
    string? PartLotCode, string OrderNumber, string Recipient, string Warehouse, ShipmentStatus Status,
    decimal Quantity, DateOnly? PlannedFor, DateTimeOffset? ShippedAt);

public sealed record QualityImpactLot(Guid Id, string Code, Guid WorkOrderId, string WorkOrderNumber,
    string ProductCode, string ProductName, long Good, long Scrap, string? ProductionWarehouse,
    bool IsHeld, QualityDisposition? Decision, string? Reason, decimal Planned, decimal Shipped);

public sealed record QualityImpactReport(QualityMaterial Material, IReadOnlyList<QualityImpactLot> Lots,
    IReadOnlyList<QualityImpactShipment> Shipments);

public sealed class QualityImpactService(IQualityImpactRepository repository)
{
    public async Task<QualityImpactReport?> GetAsync(Guid materialId, CancellationToken token)
    {
        var source = await repository.FindAsync(materialId, token);
        if (source is null)
            return null;

        var byLot = source.Shipments.Where(shipment => shipment.PartLotId.HasValue).ToLookup(shipment => shipment.PartLotId!.Value);
        var lots = source.Orders.SelectMany(order => order.PartLots.Select(lot =>
        {
            var quantities = lot.Reports.Select(ProductionReportQuantities.From).ToArray();
            var shipments = byLot[lot.Id];
            return new QualityImpactLot(lot.Id, lot.Code, order.Id, order.Number, order.Product.Code, order.Product.Name,
                quantities.Sum(quantity => (long)quantity.Good), quantities.Sum(quantity => (long)quantity.Scrap),
                order.Inventory is { PostedAt: not null } inventory ? inventory.Warehouse.Name : null,
                ProductionService.IsHeldForQuality(lot), lot.Review?.Decision, lot.DirectBlockReason ?? lot.Review?.DecisionReason,
                shipments.Where(shipment => shipment.Status == ShipmentStatus.Planned).Sum(shipment => shipment.Quantity),
                shipments.Where(shipment => shipment.Status == ShipmentStatus.Shipped).Sum(shipment => shipment.Quantity));
        })).OrderBy(lot => lot.WorkOrderNumber).ThenBy(lot => lot.Code).ToArray();

        var material = source.Material;
        return new(new QualityMaterial(material.Id, material.Code, material.BlockedAt, material.BlockReason), lots, source.Shipments);
    }
}
