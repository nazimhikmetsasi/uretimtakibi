using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public record SaveShipment(Guid SalesOrderId, Guid WarehouseId, string? DocumentNo, string? Notes,
    List<SaveShipmentLine> Lines);
public record SaveShipmentLine(Guid SalesOrderLineId, Guid ProductId, decimal Quantity)
{
    public Guid? PartLotId { get; init; }
}

public sealed record ShipmentLotChoice(Guid Id, string Code, string Warehouse, decimal AvailableQuantity);
public sealed record ShipmentLotChoices(string WorkOrderNumber, IReadOnlyList<ShipmentLotChoice> Available);
public record PlanShipment(SaveShipment Shipment, DateOnly PlannedFor, Guid RequestId);

public record ShipmentSummary(Guid Id, string ShipmentNo, string OrderNo, string WarehouseName,
    DateTimeOffset ShipmentDate, ShipmentStatus Status, int LineCount)
{
    public DateOnly? PlannedFor { get; init; }
}

public record ShipmentDetail(Guid Id, string ShipmentNo, Guid SalesOrderId, string OrderNo,
    Guid WarehouseId, string WarehouseName, DateTimeOffset ShipmentDate, string? DocumentNo,
    ShipmentStatus Status, string? Notes, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<ShipmentLineDetail> Lines)
{
    public DateOnly? PlannedFor { get; init; }
    public string? DispatchedBy { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
    public string? CancelledBy { get; init; }
}

public record ShipmentLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName, decimal Quantity)
{
    public Guid SalesOrderLineId { get; init; }
    public ProductUnit Unit { get; init; }
    public string? PartLotCode { get; init; }
}

public record ShipmentDocument(ShipmentDetail Shipment, string RecipientName, string RecipientAddress, string? WarehouseLocation);

public sealed partial class SalesService
{
    public async Task<IReadOnlyList<ShipmentSummary>> ListShipmentsAsync(Guid? orderId = null, CancellationToken token = default) =>
        (await repository.ListShipmentsAsync(orderId, token)).Select(ShipmentSummaryFrom).ToArray();

    public async Task<ShipmentDetail?> GetShipmentAsync(Guid id, CancellationToken token = default) =>
        await repository.GetShipmentAsync(id, token) is { } shipment ? ShipmentDetailFrom(shipment) : null;

    public async Task<ShipmentDocument?> GetShipmentDocumentAsync(Guid id, CancellationToken token = default)
    {
        if (await repository.GetShipmentAsync(id, token) is not { Status: ShipmentStatus.Shipped } shipment)
            return null;

        var customer = shipment.SalesOrder.Customer;
        return new(ShipmentDetailFrom(shipment),
            shipment.RecipientName ?? customer.Title,
            shipment.RecipientAddress ?? RecipientAddress(customer),
            shipment.DispatchWarehouseName is null ? shipment.Warehouse.Location : shipment.DispatchWarehouseLocation);
    }

    public Task<Shipment> PlanShipmentAsync(PlanShipment plan, string createdBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            if (plan.RequestId == Guid.Empty)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sevk planı isteği geçersiz. Formu yenileyin.");

            var input = plan.Shipment;
            var order = await GetLockedOrderAsync(input.SalesOrderId, ct);
            if (await repository.FindShipmentPlanAsync(plan.RequestId, ct) is { } existing)
            {
                if (!MatchesPlan(existing, plan, createdBy))
                    throw new ProductionRuleException(ProductionError.Conflict, "Bu istek farklı sevk bilgileriyle kaydedildi.");
                return existing;
            }

            var now = clock.GetUtcNow();
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, ShiftSchedulingService.TimeZone).DateTime);
            if (plan.PlannedFor < today)
                throw new ProductionRuleException(ProductionError.InvalidTime, "Planlanan sevk tarihi bugünden önce olamaz.");

            await ValidateNewShipmentAsync(order, input, ct);
            var shipment = await NewShipmentAsync(input, createdBy, now, plan.PlannedFor, plan.RequestId, ct);
            await repository.AddShipmentAsync(shipment, ct);
            await repository.SaveAsync(ct);
            return shipment;
        }, token);

    public Task<Shipment> CreateShipmentAsync(SaveShipment input, string createdBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            var order = await GetLockedOrderAsync(input.SalesOrderId, ct);
            var warehouse = await ValidateNewShipmentAsync(order, input, ct);
            var now = clock.GetUtcNow();
            var shipment = await NewShipmentAsync(input, createdBy, now, null, null, ct);
            await DispatchCoreAsync(shipment, order, warehouse, createdBy, now, ct);
            await repository.AddShipmentAsync(shipment, ct);
            await repository.SaveAsync(ct);
            return shipment;
        }, token);

    public async Task DispatchShipmentAsync(Guid id, string dispatchedBy, CancellationToken token = default)
    {
        var orderId = await GetShipmentOrderIdAsync(id, token);
        await repository.InTransactionAsync(async ct =>
        {
            var order = await GetLockedOrderAsync(orderId, ct);
            var shipment = await RequireShipmentAsync(id, ct);
            if (shipment.Status == ShipmentStatus.Shipped)
                return true;
            if (shipment.Status != ShipmentStatus.Planned)
                throw new ProductionRuleException(ProductionError.Conflict, "Yalnızca açık sevk planı onaylanabilir.");

            EnsureOrderCanShip(order);
            var warehouse = await RequireWarehouseAsync(shipment.WarehouseId, ct);
            ValidateShipmentLines(order, ShipmentLines(shipment), new Dictionary<Guid, decimal>());
            var otherShipments = (await repository.ListShipmentsAsync(order.Id, ct))
                .Where(other => other.Id != shipment.Id).ToArray();
            await ValidateShipmentLotsAsync(order.Id, warehouse.Id, ShipmentLines(shipment), otherShipments, ct);
            await DispatchCoreAsync(shipment, order, warehouse, dispatchedBy, clock.GetUtcNow(), ct);
            await repository.SaveAsync(ct);
            return true;
        }, token);
    }

    public async Task CancelShipmentAsync(Guid id, string cancelledBy, CancellationToken token = default)
    {
        var orderId = await GetShipmentOrderIdAsync(id, token);
        await repository.InTransactionAsync(async ct =>
        {
            await GetLockedOrderAsync(orderId, ct);
            var shipment = await RequireShipmentAsync(id, ct);
            if (shipment.Status == ShipmentStatus.Cancelled)
                return true;
            if (shipment.Status != ShipmentStatus.Planned)
                throw new ProductionRuleException(ProductionError.Conflict, "Yalnızca açık sevk planı iptal edilebilir.");

            shipment.Status = ShipmentStatus.Cancelled;
            shipment.CancelledAt = clock.GetUtcNow();
            shipment.CancelledBy = cancelledBy;
            await repository.SaveAsync(ct);
            return true;
        }, token);
    }

    private async Task<SalesOrder> GetLockedOrderAsync(Guid id, CancellationToken token)
    {
        if (await repository.LockOrderAsync(id, token) && await repository.GetOrderAsync(id, token) is { } order)
            return order;
        throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
    }

    private async Task<Guid> GetShipmentOrderIdAsync(Guid id, CancellationToken token) =>
        await repository.FindShipmentOrderIdAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sevkiyat bulunamadı.");

    private async Task<Shipment> RequireShipmentAsync(Guid id, CancellationToken token) =>
        await repository.GetShipmentAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sevkiyat bulunamadı.");

    private async Task<Warehouse> ValidateNewShipmentAsync(SalesOrder order, SaveShipment input, CancellationToken token)
    {
        EnsureOrderCanShip(order);
        var warehouse = await RequireWarehouseAsync(input.WarehouseId, token);
        ValidateText(input.DocumentNo, 30, "İrsaliye numarası");
        ValidateText(input.Notes, 500, "Not");
        var shipments = await repository.ListShipmentsAsync(order.Id, token);
        ValidateShipmentLines(order, input.Lines, PlannedShipmentQuantities(shipments));
        await ValidateShipmentLotsAsync(order.Id, warehouse.Id, input.Lines, shipments, token);
        return warehouse;
    }

    private async Task<Warehouse> RequireWarehouseAsync(Guid id, CancellationToken token) =>
        await repository.GetWarehouseAsync(id, token) is { IsActive: true } warehouse
            ? warehouse
            : throw new ProductionRuleException(ProductionError.NotFound, "Aktif depo bulunamadı.");

    private static void EnsureOrderCanShip(SalesOrder order)
    {
        if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped))
            throw new ProductionRuleException(ProductionError.Conflict, "Bu sipariş sevkiyata açık değil.");
    }

    private static void ValidateShipmentLines(SalesOrder order, IReadOnlyCollection<SaveShipmentLine> lines,
        IReadOnlyDictionary<Guid, decimal> planned)
    {
        if (lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sevkiyat en az bir kalem içermelidir.");

        var orderLines = order.Lines.ToDictionary(line => line.Id);
        var seenLines = new HashSet<Guid>();
        foreach (var line in lines)
        {
            if (!seenLines.Add(line.SalesOrderLineId) || !orderLines.TryGetValue(line.SalesOrderLineId, out var orderLine)
                || orderLine.ProductId != line.ProductId)
                throw new ProductionRuleException(ProductionError.Conflict, "Sevkiyat kalemleri seçilen siparişle eşleşmeli ve tekil olmalı.");

            var available = orderLine.Quantity - orderLine.ShippedQuantity - planned.GetValueOrDefault(orderLine.Id);
            if (line.Quantity <= 0 || decimal.Round(line.Quantity, 6) != line.Quantity || line.Quantity > available)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sevk miktarı pozitif olmalı ve kullanılabilir sipariş miktarını aşmamalı.");
        }
    }

    private async Task<Shipment> NewShipmentAsync(SaveShipment input, string createdBy, DateTimeOffset now,
        DateOnly? plannedFor, Guid? requestId, CancellationToken token)
    {
        var sequence = await repository.GetNextShipmentSequenceAsync(now, token);
        return new()
        {
            Id = Guid.CreateVersion7(),
            ShipmentNo = $"SH-{now:yyyyMMdd}-{sequence:D4}",
            SalesOrderId = input.SalesOrderId,
            WarehouseId = input.WarehouseId,
            PlanRequestId = requestId,
            PlannedFor = plannedFor,
            ShipmentDate = now,
            DocumentNo = NormalizeShipmentText(input.DocumentNo),
            Notes = NormalizeShipmentText(input.Notes),
            CreatedBy = createdBy,
            CreatedAt = now,
            Lines = input.Lines.Select(line => new ShipmentLine
            {
                Id = Guid.CreateVersion7(),
                SalesOrderLineId = line.SalesOrderLineId,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                PartLotId = line.PartLotId
            }).ToList()
        };
    }

    private async Task DispatchCoreAsync(Shipment shipment, SalesOrder order, Warehouse warehouse, string actor,
        DateTimeOffset now, CancellationToken token)
    {
        foreach (var group in shipment.Lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
        {
            await stockService.CreateMovementAsync(new SaveStockMovement(
                warehouse.Id, group.Key, StockMovementType.SaleOut, group.Sum(line => line.Quantity),
                0, shipment.DocumentNo ?? shipment.ShipmentNo, nameof(Shipment), shipment.Id, shipment.Notes), actor, token);
        }

        var orderLines = order.Lines.ToDictionary(line => line.Id);
        foreach (var line in shipment.Lines)
        {
            var orderLine = orderLines[line.SalesOrderLineId];
            orderLine.ShippedQuantity += line.Quantity;
            line.DispatchProductCode = orderLine.Product.Code;
            line.DispatchProductName = orderLine.Product.Name;
            line.DispatchUnit = orderLine.Product.Unit;
        }

        shipment.Status = ShipmentStatus.Shipped;
        shipment.ShipmentDate = now;
        shipment.DispatchedBy = actor;
        shipment.RecipientName = order.Customer.Title;
        shipment.RecipientAddress = RecipientAddress(order.Customer);
        shipment.DispatchWarehouseName = warehouse.Name;
        shipment.DispatchWarehouseLocation = warehouse.Location;

        order.Status = order.Lines.All(line => line.ShippedQuantity == line.Quantity)
            ? SalesOrderStatus.Shipped
            : SalesOrderStatus.PartiallyShipped;
        if (order.Status == SalesOrderStatus.Shipped && await IsFullyInvoicedAsync(order, token))
            order.Status = SalesOrderStatus.Invoiced;
    }

    private static Dictionary<Guid, decimal> PlannedShipmentQuantities(IEnumerable<Shipment> shipments) =>
        shipments.Where(shipment => shipment.Status == ShipmentStatus.Planned).SelectMany(shipment => shipment.Lines)
            .GroupBy(line => line.SalesOrderLineId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));

    private static SaveShipmentLine[] ShipmentLines(Shipment shipment) =>
        shipment.Lines.Select(line => new SaveShipmentLine(line.SalesOrderLineId, line.ProductId, line.Quantity)
        { PartLotId = line.PartLotId }).ToArray();

    private static bool MatchesPlan(Shipment existing, PlanShipment plan, string actor) =>
        existing.SalesOrderId == plan.Shipment.SalesOrderId && existing.WarehouseId == plan.Shipment.WarehouseId
        && existing.PlannedFor == plan.PlannedFor && existing.CreatedBy == actor
        && existing.DocumentNo == NormalizeShipmentText(plan.Shipment.DocumentNo)
        && existing.Notes == NormalizeShipmentText(plan.Shipment.Notes)
        && ShipmentLines(existing).OrderBy(line => line.SalesOrderLineId)
            .SequenceEqual(plan.Shipment.Lines.OrderBy(line => line.SalesOrderLineId));

    private static string? NormalizeShipmentText(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string RecipientAddress(Company customer) =>
        string.Join(", ", new[] { customer.Address, customer.City }.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static ShipmentSummary ShipmentSummaryFrom(Shipment shipment) =>
        new(shipment.Id, shipment.ShipmentNo, shipment.SalesOrder.OrderNo,
            shipment.DispatchWarehouseName ?? shipment.Warehouse.Name, shipment.ShipmentDate, shipment.Status, shipment.Lines.Count)
        {
            PlannedFor = shipment.PlannedFor
        };

    private static ShipmentDetail ShipmentDetailFrom(Shipment shipment) =>
        new(shipment.Id, shipment.ShipmentNo, shipment.SalesOrderId, shipment.SalesOrder.OrderNo,
            shipment.WarehouseId, shipment.DispatchWarehouseName ?? shipment.Warehouse.Name,
            shipment.ShipmentDate, shipment.DocumentNo, shipment.Status, shipment.Notes, shipment.CreatedBy, shipment.CreatedAt,
            shipment.Lines.OrderBy(line => line.Id).Select(line => new ShipmentLineDetail(line.Id, line.ProductId,
                line.DispatchProductCode ?? line.Product.Code, line.DispatchProductName ?? line.Product.Name, line.Quantity)
            {
                SalesOrderLineId = line.SalesOrderLineId,
                PartLotCode = line.PartLot?.Code,
                Unit = line.DispatchUnit ?? line.Product.Unit
            }).ToArray())
        {
            PlannedFor = shipment.PlannedFor,
            DispatchedBy = shipment.Status == ShipmentStatus.Shipped ? shipment.DispatchedBy ?? shipment.CreatedBy : null,
            CancelledAt = shipment.CancelledAt,
            CancelledBy = shipment.CancelledBy
        };
}
