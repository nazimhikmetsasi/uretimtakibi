using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class SalesService
{
    public async Task<IReadOnlyDictionary<Guid, ShipmentLotChoices>> GetShipmentLotChoicesAsync(
        Guid orderId, CancellationToken token = default)
    {
        var production = await repository.ListProductionOrdersAsync(orderId, token);
        if (production.Count == 0)
            return new Dictionary<Guid, ShipmentLotChoices>();

        var shipments = await repository.ListShipmentsAsync(orderId, token);
        var allocations = ShipmentLotAllocations(shipments);
        var shipped = ShippedLotQuantities(shipments);
        return production.ToDictionary(order => order.SalesOrderLineId!.Value, order =>
        {
            var available = CanUsePostedStock(order, shipped) && !HasUnverifiedShipment(order, shipments)
                ? order.PartLots.Where(lot => lot.ClosedAt is not null && !ProductionService.IsHeldForQuality(lot))
                    .Select(lot => new ShipmentLotChoice(lot.Id, lot.Code, order.Inventory!.Warehouse.Name,
                        GoodQuantity(lot) - allocations.GetValueOrDefault(lot.Id)))
                    .Where(lot => lot.AvailableQuantity > 0)
                    .OrderBy(lot => lot.Code).ToArray()
                : [];
            return new ShipmentLotChoices(order.Number, available);
        });
    }

    private async Task ValidateShipmentLotsAsync(Guid orderId, Guid warehouseId, IEnumerable<SaveShipmentLine> lines,
        IReadOnlyList<Shipment> existing, CancellationToken token)
    {
        // The sales repository holds its serializable transaction through dispatch.
        var production = (await repository.ListProductionOrdersAsync(orderId, token))
            .ToDictionary(order => order.SalesOrderLineId!.Value);
        var allocations = ShipmentLotAllocations(existing);
        var shipped = ShippedLotQuantities(existing);
        foreach (var line in lines)
        {
            if (!production.TryGetValue(line.SalesOrderLineId, out var order))
            {
                if (line.PartLotId.HasValue)
                    throw new ProductionRuleException(ProductionError.Conflict, "Parça lotu yalnızca MES iş emrine bağlı kalemde seçilebilir.");
                continue;
            }

            var lot = order.PartLots.SingleOrDefault(item => item.Id == line.PartLotId);
            if (lot is null || order.ProductId != line.ProductId)
                throw new ProductionRuleException(ProductionError.Conflict, $"Bu kalem için {order.Number} iş emrine ait bir parça lotu seç.");
            if (ProductionService.IsHeldForQuality(lot))
                throw new ProductionRuleException(ProductionError.BlockedPartLot, $"{lot.Code} kalite incelemesinde veya karantinada. Sevk edilemez.");
            if (lot.ClosedAt is null || !CanUsePostedStock(order, shipped) || order.Inventory!.WarehouseId != warehouseId)
                throw new ProductionRuleException(ProductionError.Conflict,
                    $"{lot.Code} için kapanmış lot ve güncel üretim stok girişi gerekli. Sevk deposu üretim giriş deposuyla eşleşmeli.");
            if (HasUnverifiedShipment(order, existing))
                throw new ProductionRuleException(ProductionError.Conflict,
                    "Bu iş emrinden sonra lot bilgisi olmadan sevk edilen bir kalem var. Yeni sevkten önce stok ve sevk kaydını doğrulayın.");
            if (decimal.Truncate(line.Quantity) != line.Quantity
                || line.Quantity > GoodQuantity(lot) - allocations.GetValueOrDefault(lot.Id))
                throw new ProductionRuleException(ProductionError.InvalidQuantity,
                    $"{lot.Code} için tam adet gir. Miktar, lotun plan ve sevk sonrası kalan sağlam adedini aşamaz.");
        }
    }

    private static bool CanUsePostedStock(WorkOrder order, IReadOnlyDictionary<Guid, long> shipped) =>
        order.ClosedAt is not null && order.Inventory is { PostedAt: not null } inventory
        && inventory.PostedGood == ProductionService.CountInventoryOutput(order, shipped).EligibleGood;

    private static bool HasUnverifiedShipment(WorkOrder order, IEnumerable<Shipment> shipments) =>
        order.PartLots.Count != 0 && shipments.Any(shipment => shipment.Status == ShipmentStatus.Shipped
            && shipment.ShipmentDate >= order.PartLots.Min(lot => lot.OpenedAt)
            && shipment.Lines.Any(line => line.SalesOrderLineId == order.SalesOrderLineId && line.PartLotId is null));

    private static Dictionary<Guid, decimal> ShipmentLotAllocations(IEnumerable<Shipment> shipments) =>
        shipments.Where(shipment => shipment.Status is ShipmentStatus.Planned or ShipmentStatus.Shipped)
            .SelectMany(shipment => shipment.Lines).Where(line => line.PartLotId.HasValue)
            .GroupBy(line => line.PartLotId!.Value).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));

    private static Dictionary<Guid, long> ShippedLotQuantities(IEnumerable<Shipment> shipments) =>
        ShipmentLotAllocations(shipments.Where(shipment => shipment.Status == ShipmentStatus.Shipped))
            .ToDictionary(lot => lot.Key, lot => decimal.ToInt64(lot.Value));

    private static long GoodQuantity(PartLot lot) =>
        lot.Reports.Sum(report => (long)ProductionReportQuantities.From(report).Good);
}
