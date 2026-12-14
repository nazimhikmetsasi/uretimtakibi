using UretimTakibi.Domain;

namespace UretimTakibi.Application;

// --- Sales DTOs ---
public record SaveSalesOrder(Guid CustomerId, DateTimeOffset OrderDate, DateTimeOffset? RequestedDeliveryDate,
    string? Notes, List<SaveSalesOrderLine> Lines);
public record SaveSalesOrderLine(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal DiscountRate, decimal VatRate);
public record SalesOrderSummary(Guid Id, string OrderNo, string CustomerTitle, DateTimeOffset OrderDate,
    SalesOrderStatus Status, decimal GrandTotal, int LineCount);
public record SalesOrderDetail(Guid Id, string OrderNo, Guid CustomerId, string CustomerTitle,
    DateTimeOffset OrderDate, DateTimeOffset? RequestedDeliveryDate, SalesOrderStatus Status, string? Notes,
    string CreatedBy, string? ApprovedBy, DateTimeOffset? ApprovedAt, DateTimeOffset CreatedAt,
    IReadOnlyList<SalesOrderLineDetail> Lines, IReadOnlyList<ShipmentSummary> Shipments)
{
    public bool CanPlanProduction => Status is SalesOrderStatus.Confirmed or SalesOrderStatus.InProduction
        or SalesOrderStatus.PartiallyShipped;
}
public record SalesOrderLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal DiscountRate, decimal VatRate,
    decimal ShippedQuantity, decimal LineTotal)
{
    public bool CanPlanProduction { get; init; }
    public SalesProductionProgress? Production { get; init; }
}

public record SalesProductionRoute(Guid LineId, string LineCode, Guid ShiftId, string ShiftCode);
public record SalesProductionProgress(Guid WorkOrderId, string Number, int TargetQuantity, long GoodQuantity, DateTimeOffset? ClosedAt);
public record PlanSalesProduction(Guid OrderId, Guid OrderLineId, Guid LineId, Guid ShiftId, ProductionActor Actor);

public record SaveShipment(Guid SalesOrderId, Guid WarehouseId, string? DocumentNo, string? Notes,
    List<SaveShipmentLine> Lines);
public record SaveShipmentLine(Guid SalesOrderLineId, Guid ProductId, decimal Quantity);
public record ShipmentSummary(Guid Id, string ShipmentNo, string OrderNo, string WarehouseName,
    DateTimeOffset ShipmentDate, ShipmentStatus Status, int LineCount);
public record ShipmentDetail(Guid Id, string ShipmentNo, Guid SalesOrderId, string OrderNo,
    Guid WarehouseId, string WarehouseName, DateTimeOffset ShipmentDate, string? DocumentNo,
    ShipmentStatus Status, string? Notes, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<ShipmentLineDetail> Lines);
public record ShipmentLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName, decimal Quantity);

public record SaveSalesInvoice(Guid CustomerId, Guid? SalesOrderId, Guid? ShipmentId,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, string InvoiceNo, string? Notes,
    List<SaveSalesInvoiceLine> Lines);
public record SaveSalesInvoiceLine(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal DiscountRate, decimal VatRate);
public record SalesInvoiceSummary(Guid Id, string InvoiceNo, string CustomerTitle,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, InvoiceStatus Status, decimal GrandTotal);
public record SalesInvoiceDetail(Guid Id, string InvoiceNo, Guid CustomerId, string CustomerTitle,
    Guid? SalesOrderId, string? OrderNo, Guid? ShipmentId, string? ShipmentNo,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, InvoiceStatus Status, string? Notes,
    string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<SalesInvoiceLineDetail> Lines,
    decimal TotalBeforeVat, decimal TotalDiscount, decimal TotalVat, decimal GrandTotal);
public record SalesInvoiceLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal DiscountRate, decimal VatRate, decimal VatAmount, decimal LineTotal);

public interface ISalesRepository
{
    Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(SalesOrderStatus? status, Guid? customerId, CancellationToken token);
    Task<SalesOrder?> GetOrderAsync(Guid id, CancellationToken token);
    Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token);
    Task AddOrderAsync(SalesOrder order, CancellationToken token);
    Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token);
    Task<IReadOnlyList<WorkOrder>> ListProductionOrdersAsync(Guid orderId, CancellationToken token);
    Task<bool> LockProductionOrderPlanningAsync(Guid orderId, CancellationToken token);
    Task<WorkOrder?> FindProductionOrderAsync(Guid orderLineId, CancellationToken token);
    Task<IReadOnlyList<SalesProductionRoute>> ListProductionRoutesAsync(string actorId, CancellationToken token);
    Task<SalesProductionRoute?> FindProductionRouteAsync(Guid lineId, Guid shiftId, string actorId, CancellationToken token);
    void AddProductionOrder(WorkOrder order);

    Task<IReadOnlyList<Shipment>> ListShipmentsAsync(Guid? orderId, CancellationToken token);
    Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token);
    Task AddShipmentAsync(Shipment shipment, CancellationToken token);
    Task<int> GetNextShipmentSequenceAsync(DateTimeOffset date, CancellationToken token);

    Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token);
    Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken token);
    Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token);
    Task<bool> HasInvoiceForShipmentAsync(Guid shipmentId, CancellationToken token);
    Task<IReadOnlyList<(Guid ProductId, decimal Quantity)>> ListOrderInvoiceQuantitiesAsync(
        Guid orderId, CancellationToken token, bool approvedOnly = false);
    Task AddInvoiceAsync(SalesInvoice invoice, CancellationToken token);

    Task<Company?> GetCustomerAsync(Guid id, CancellationToken token);
    Task<Product?> GetProductAsync(Guid id, CancellationToken token);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token);
    Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token);
    Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token);

    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken token);
    Task SaveAsync(CancellationToken token);
}

public sealed class SalesService(ISalesRepository repository, StockService stockService, TimeProvider clock)
{
    // --- Orders ---

    public async Task<IReadOnlyList<SalesOrderSummary>> ListOrdersAsync(
        SalesOrderStatus? status = null, Guid? customerId = null, CancellationToken token = default)
    {
        var orders = await repository.ListOrdersAsync(status, customerId, token);
        return orders.Select(o => new SalesOrderSummary(o.Id, o.OrderNo, o.Customer.Title, o.OrderDate,
            o.Status, o.Lines.Sum(l => l.LineTotal), o.Lines.Count)).ToList();
    }

    public async Task<SalesOrderDetail?> GetOrderAsync(Guid id, CancellationToken token = default)
    {
        var o = await repository.GetOrderAsync(id, token);
        if (o is null) return null;
        var shipments = await repository.ListShipmentsAsync(o.Id, token);
        var production = (await repository.ListProductionOrdersAsync(o.Id, token))
            .ToDictionary(order => order.SalesOrderLineId!.Value, Progress);
        return new SalesOrderDetail(o.Id, o.OrderNo, o.CustomerId, o.Customer.Title,
            o.OrderDate, o.RequestedDeliveryDate, o.Status, o.Notes,
            o.CreatedBy, o.ApprovedBy, o.ApprovedAt, o.CreatedAt,
            o.Lines.OrderBy(l => l.SortOrder).Select(l => new SalesOrderLineDetail(l.Id, l.ProductId,
                l.Product.Code, l.Product.Name, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate,
                l.ShippedQuantity, l.LineTotal)
            {
                CanPlanProduction = IsPlannable(l),
                Production = production.GetValueOrDefault(l.Id)
            }).ToList(),
            shipments.Select(s => new ShipmentSummary(s.Id, s.ShipmentNo, o.OrderNo,
                s.Warehouse.Name, s.ShipmentDate, s.Status, s.Lines.Count)).ToList());
    }

    public Task<IReadOnlyList<SalesProductionRoute>> ListProductionRoutesAsync(ProductionActor actor, CancellationToken token = default) =>
        actor.IsSupervisor ? repository.ListProductionRoutesAsync(actor.Id, token)
            : Task.FromResult<IReadOnlyList<SalesProductionRoute>>([]);

    public Task<SalesProductionProgress> PlanProductionAsync(PlanSalesProduction plan, CancellationToken token = default)
    {
        if (!plan.Actor.IsSupervisor)
            throw new ProductionRuleException(ProductionError.Forbidden, "İş emri oluşturmak için vardiya sorumlusu yetkisi gerekli.");

        return repository.InTransactionAsync(async ct =>
        {
            if (!await repository.LockProductionOrderPlanningAsync(plan.OrderId, ct))
                throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");

            var order = await repository.GetOrderAsync(plan.OrderId, ct)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
            var line = order.Lines.SingleOrDefault(item => item.Id == plan.OrderLineId)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Seçilen kalem bu siparişe ait değil.");
            var existing = await repository.FindProductionOrderAsync(line.Id, ct);
            if (existing is not null)
            {
                if (existing.LineId == plan.LineId && existing.ShiftId == plan.ShiftId)
                    return Progress(existing);
                throw new ProductionRuleException(ProductionError.Conflict, "Bu sipariş kalemi için zaten bir iş emri var.");
            }
            if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped))
                throw new ProductionRuleException(ProductionError.Conflict, "Bu sipariş iş emri oluşturmaya açık değil.");
            if (!IsPlannable(line))
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Üretime açmak için kalan miktar tam adet ve ürünün ideal çevrim süresi pozitif olmalı.");

            var route = await repository.FindProductionRouteAsync(plan.LineId, plan.ShiftId, plan.Actor.Id, ct)
                ?? throw new ProductionRuleException(ProductionError.Forbidden, "Yetkili olduğun bir hat ve açık vardiya seç.");
            var number = FormattableString.Invariant($"SAT-{order.OrderNo}-{line.SortOrder + 1}");
            if (number.Length > 32)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "İş emri numarası desteklenen uzunluğu aşıyor.");

            var production = ProductionService.NewWorkOrder(number, route.LineId, route.ShiftId, line.Product,
                decimal.ToInt32(line.Quantity - line.ShippedQuantity), salesOrderLineId: line.Id);
            repository.AddProductionOrder(production);
            if (order.Status == SalesOrderStatus.Confirmed)
                order.Status = SalesOrderStatus.InProduction;

            await repository.SaveAsync(ct);
            return Progress(production);
        }, token);
    }

    private static bool IsPlannable(SalesOrderLine line)
    {
        var remaining = line.Quantity - line.ShippedQuantity;
        return line.Product is { Type: ProductType.Finished, Unit: ProductUnit.Piece, IdealCycleSeconds: > 0 }
            && remaining > 0 && remaining <= int.MaxValue && remaining == decimal.Truncate(remaining);
    }

    private static SalesProductionProgress Progress(WorkOrder order) =>
        new(order.Id, order.Number, order.TargetQuantity,
            order.PartLots.SelectMany(lot => lot.Reports).Sum(report => (long)ProductionReportQuantities.From(report).Good),
            order.ClosedAt);

    public Task<SalesOrder> CreateOrderAsync(SaveSalesOrder dto, string createdBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            await ValidateOrderAsync(dto, ct);

            var now = clock.GetUtcNow();
            var seq = await repository.GetNextOrderSequenceAsync(now, ct);
            var orderNo = $"SO-{now:yyyyMMdd}-{seq:D4}";

            var order = new SalesOrder
            {
                Id = Guid.CreateVersion7(),
                OrderNo = orderNo,
                CustomerId = dto.CustomerId,
                OrderDate = dto.OrderDate,
                RequestedDeliveryDate = dto.RequestedDeliveryDate,
                Notes = dto.Notes,
                CreatedBy = createdBy,
                CreatedAt = now,
                Lines = dto.Lines.Select((l, i) => new SalesOrderLine
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = l.ProductId,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    DiscountRate = l.DiscountRate,
                    VatRate = l.VatRate,
                    SortOrder = i
                }).ToList()
            };

            await repository.AddOrderAsync(order, ct);
            await repository.SaveAsync(token);
            return order;
        }, token);

    public Task UpdateOrderAsync(Guid id, SaveSalesOrder dto, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            var order = await repository.GetOrderAsync(id, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sipariş bulunamadı.");
            if (order.Status != SalesOrderStatus.Quote)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sadece teklif durumundaki sipariş düzenlenebilir.");
            await ValidateOrderAsync(dto, ct);

            order.CustomerId = dto.CustomerId;
            order.OrderDate = dto.OrderDate;
            order.RequestedDeliveryDate = dto.RequestedDeliveryDate;
            order.Notes = dto.Notes;

            order.Lines.Clear();
            order.Lines.AddRange(dto.Lines.Select((l, i) => new SalesOrderLine
            {
                Id = Guid.CreateVersion7(),
                SalesOrderId = order.Id,
                ProductId = l.ProductId,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountRate = l.DiscountRate,
                VatRate = l.VatRate,
                SortOrder = i
            }));

            await repository.SaveAsync(token);
            return true;
        }, token);

    public Task ConfirmOrderAsync(Guid id, string approvedBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            var order = await repository.GetOrderAsync(id, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sipariş bulunamadı.");
            if (order.Status != SalesOrderStatus.Quote)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sadece teklif durumundaki sipariş onaylanabilir.");
            if (order.CreatedBy == approvedBy)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Kendi oluşturduğunuz siparişi onaylayamazsınız.");

            order.Status = SalesOrderStatus.Confirmed;
            order.ApprovedBy = approvedBy;
            order.ApprovedAt = clock.GetUtcNow();
            await repository.SaveAsync(token);
            return true;
        }, token);

    public Task CancelOrderAsync(Guid id, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            var order = await repository.GetOrderAsync(id, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sipariş bulunamadı.");
            if (order.Status is SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped or SalesOrderStatus.Shipped or SalesOrderStatus.Invoiced)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Üretime açılmış, sevk edilmiş veya faturalanmış sipariş iptal edilemez.");

            if ((await repository.ListOrderInvoiceQuantitiesAsync(id, ct)).Count > 0)
                throw new ProductionRuleException(ProductionError.Conflict, "Fatura kaydı olan sipariş iptal edilemez.");

            order.Status = SalesOrderStatus.Cancelled;
            await repository.SaveAsync(token);
            return true;
        }, token);

    // --- Shipments ---

    public async Task<IReadOnlyList<ShipmentSummary>> ListShipmentsAsync(Guid? orderId = null, CancellationToken token = default)
    {
        var shipments = await repository.ListShipmentsAsync(orderId, token);
        return shipments.Select(s => new ShipmentSummary(s.Id, s.ShipmentNo,
            s.SalesOrder.OrderNo, s.Warehouse.Name, s.ShipmentDate, s.Status, s.Lines.Count)).ToList();
    }

    public async Task<ShipmentDetail?> GetShipmentAsync(Guid id, CancellationToken token = default)
    {
        var s = await repository.GetShipmentAsync(id, token);
        if (s is null) return null;
        return new ShipmentDetail(s.Id, s.ShipmentNo, s.SalesOrderId, s.SalesOrder.OrderNo,
            s.WarehouseId, s.Warehouse.Name, s.ShipmentDate, s.DocumentNo, s.Status, s.Notes,
            s.CreatedBy, s.CreatedAt,
            s.Lines.Select(l => new ShipmentLineDetail(l.Id, l.ProductId,
                l.Product.Code, l.Product.Name, l.Quantity)).ToList());
    }

    public Task<Shipment> CreateShipmentAsync(SaveShipment dto, string createdBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            if (dto.Lines.Count == 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sevkiyat en az bir kalem içermelidir.");

            var order = await repository.GetOrderAsync(dto.SalesOrderId, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sipariş bulunamadı.");
            if (order.Status is not (SalesOrderStatus.Confirmed or SalesOrderStatus.InProduction or SalesOrderStatus.PartiallyShipped))
                throw new ProductionRuleException(ProductionError.Conflict, "Bu sipariş sevkiyata açık değil.");
            if (await repository.GetWarehouseAsync(dto.WarehouseId, ct) is not { IsActive: true })
                throw new ProductionRuleException(ProductionError.NotFound, "Aktif depo bulunamadı.");
            ValidateText(dto.DocumentNo, 30, "İrsaliye numarası");
            ValidateText(dto.Notes, 500, "Not");

            var orderLines = order.Lines.ToDictionary(line => line.Id);
            var seenLines = new HashSet<Guid>();
            foreach (var line in dto.Lines)
            {
                if (!seenLines.Add(line.SalesOrderLineId)
                    || !orderLines.TryGetValue(line.SalesOrderLineId, out var orderLine)
                    || orderLine.ProductId != line.ProductId)
                    throw new ProductionRuleException(ProductionError.Conflict, "Sevkiyat kalemleri seçilen siparişle eşleşmeli ve tekil olmalı.");
                if (line.Quantity <= 0 || decimal.Round(line.Quantity, 6) != line.Quantity
                    || line.Quantity > orderLine.Quantity - orderLine.ShippedQuantity)
                    throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sevk miktarı pozitif olmalı ve kalan sipariş miktarını aşmamalı.");
            }

            var now = clock.GetUtcNow();
            var seq = await repository.GetNextShipmentSequenceAsync(now, ct);
            var shipmentNo = $"SH-{now:yyyyMMdd}-{seq:D4}";

            var shipment = new Shipment
            {
                Id = Guid.CreateVersion7(),
                ShipmentNo = shipmentNo,
                SalesOrderId = dto.SalesOrderId,
                WarehouseId = dto.WarehouseId,
                ShipmentDate = now,
                DocumentNo = dto.DocumentNo,
                Notes = dto.Notes,
                Status = ShipmentStatus.Shipped,
                CreatedBy = createdBy,
                CreatedAt = now,
                Lines = dto.Lines.Select(l => new ShipmentLine
                {
                    Id = Guid.CreateVersion7(),
                    SalesOrderLineId = l.SalesOrderLineId,
                    ProductId = l.ProductId,
                    Quantity = l.Quantity
                }).ToList()
            };

            foreach (var group in shipment.Lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
            {
                await stockService.CreateMovementAsync(new SaveStockMovement(
                    dto.WarehouseId, group.Key, StockMovementType.SaleOut, group.Sum(line => line.Quantity),
                    0, shipment.DocumentNo ?? shipmentNo, nameof(Shipment), shipment.Id, shipment.Notes), createdBy, ct);
            }

            foreach (var line in shipment.Lines)
                orderLines[line.SalesOrderLineId].ShippedQuantity += line.Quantity;

            order.Status = order.Lines.All(line => line.ShippedQuantity == line.Quantity)
                ? SalesOrderStatus.Shipped
                : SalesOrderStatus.PartiallyShipped;

            if (order.Status == SalesOrderStatus.Shipped && await IsFullyInvoicedAsync(order, ct))
                order.Status = SalesOrderStatus.Invoiced;

            await repository.AddShipmentAsync(shipment, ct);
            await repository.SaveAsync(token);
            return shipment;
        }, token);

    // --- Invoices ---

    public async Task<IReadOnlyList<SalesInvoiceSummary>> ListInvoicesAsync(InvoiceStatus? status = null, CancellationToken token = default)
    {
        var invoices = await repository.ListInvoicesAsync(status, token);
        return invoices.Select(i => new SalesInvoiceSummary(i.Id, i.InvoiceNo,
            i.Customer.Title, i.InvoiceDate, i.DueDate, i.Status, i.GrandTotal)).ToList();
    }

    public async Task<SalesInvoiceDetail?> GetInvoiceAsync(Guid id, CancellationToken token = default)
    {
        var i = await repository.GetInvoiceAsync(id, token);
        if (i is null) return null;
        var order = i.SalesOrderId is { } orderId ? await repository.GetOrderAsync(orderId, token) : null;
        var shipment = i.ShipmentId is { } shipmentId ? await repository.GetShipmentAsync(shipmentId, token) : null;
        return new SalesInvoiceDetail(i.Id, i.InvoiceNo, i.CustomerId, i.Customer.Title,
            i.SalesOrderId, order?.OrderNo, i.ShipmentId, shipment?.ShipmentNo,
            i.InvoiceDate, i.DueDate, i.Status, i.Notes, i.CreatedBy, i.CreatedAt,
            i.Lines.Select(l => new SalesInvoiceLineDetail(l.Id, l.ProductId,
                l.Product.Code, l.Product.Name, l.Quantity, l.UnitPrice,
                l.DiscountRate, l.VatRate, l.VatAmount, l.LineTotal)).ToList(),
            i.TotalBeforeVat, i.TotalDiscount, i.TotalVat, i.GrandTotal);
    }

    public Task<SalesInvoice> CreateInvoiceAsync(SaveSalesInvoice dto, string createdBy, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            if (dto.Lines.Count == 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Fatura en az bir kalem içermelidir.");

            var invoiceNo = dto.InvoiceNo?.Trim();
            if (string.IsNullOrWhiteSpace(invoiceNo) || invoiceNo.Length > 30)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Fatura numarası 1–30 karakter olmalı.");
            if (await repository.InvoiceNoExistsAsync(invoiceNo, ct))
                throw new ProductionRuleException(ProductionError.Conflict, $"Fatura numarası '{invoiceNo}' zaten kullanılıyor.");
            if (dto.DueDate.Date < dto.InvoiceDate.Date)
                throw new ProductionRuleException(ProductionError.InvalidTime, "Vade, fatura tarihinden önce olamaz.");
            ValidateText(dto.Notes, 500, "Not");
            await ValidateCustomerAsync(dto.CustomerId, ct);
            foreach (var line in dto.Lines)
                await ValidateLineAsync(line.ProductId, line.Quantity, line.UnitPrice, line.DiscountRate, line.VatRate, ct);

            var orderId = dto.SalesOrderId;
            if (dto.ShipmentId is { } shipmentId)
            {
                var shipment = await repository.GetShipmentAsync(shipmentId, ct);
                if (shipment is null || shipment.Status != ShipmentStatus.Shipped
                    || (orderId.HasValue && orderId.Value != shipment.SalesOrderId))
                    throw new ProductionRuleException(ProductionError.Conflict, "Sevkiyat, seçilen siparişle eşleşmeli ve tamamlanmış olmalı.");
                orderId = shipment.SalesOrderId;
                if (await repository.HasInvoiceForShipmentAsync(shipmentId, ct))
                    throw new ProductionRuleException(ProductionError.Conflict, "Bu sevkiyat için zaten bir fatura var.");
                ValidateInvoiceQuantities(dto.Lines, shipment.Lines.Select(line => (line.ProductId, line.Quantity)));
            }
            if (orderId is { } id)
            {
                var order = await repository.GetOrderAsync(id, ct);
                if (order is null || order.CustomerId != dto.CustomerId
                    || order.Status is SalesOrderStatus.Quote or SalesOrderStatus.Cancelled or SalesOrderStatus.Invoiced)
                    throw new ProductionRuleException(ProductionError.Conflict, "Sipariş bu müşteriye ait olmalı ve faturaya açık olmalı.");
                var alreadyBilled = await repository.ListOrderInvoiceQuantitiesAsync(id, ct);
                var remaining = order.Lines.Select(line => (line.ProductId, line.Quantity))
                    .Concat(alreadyBilled.Select(line => (line.ProductId, -line.Quantity)));
                ValidateInvoiceQuantities(dto.Lines, remaining);
            }

            var now = clock.GetUtcNow();
            var invoice = new SalesInvoice
            {
                Id = Guid.CreateVersion7(),
                InvoiceNo = invoiceNo,
                CustomerId = dto.CustomerId,
                SalesOrderId = orderId,
                ShipmentId = dto.ShipmentId,
                InvoiceDate = dto.InvoiceDate,
                DueDate = dto.DueDate,
                Notes = dto.Notes,
                CreatedBy = createdBy,
                CreatedAt = now,
                Lines = dto.Lines.Select(l => new SalesInvoiceLine
                {
                    Id = Guid.CreateVersion7(),
                    ProductId = l.ProductId,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    DiscountRate = l.DiscountRate,
                    VatRate = l.VatRate
                }).ToList()
            };

            await repository.AddInvoiceAsync(invoice, ct);
            await repository.SaveAsync(token);
            return invoice;
        }, token);

    public Task ApproveInvoiceAsync(Guid id, CancellationToken token = default) =>
        repository.InTransactionAsync(async ct =>
        {
            var invoice = await repository.GetInvoiceAsync(id, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Fatura bulunamadı.");
            if (invoice.Status != InvoiceStatus.Draft)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sadece taslak fatura onaylanabilir.");

            var order = invoice.SalesOrderId is { } idForOrder
                ? await repository.GetOrderAsync(idForOrder, ct)
                : null;
            if (order?.Status == SalesOrderStatus.Cancelled)
                throw new ProductionRuleException(ProductionError.Conflict, "İptal edilmiş siparişin faturası onaylanamaz.");

            var cari = await repository.GetCariAccountAsync(invoice.CustomerId, ct)
                ?? throw new ProductionRuleException(ProductionError.InvalidQuantity, "Müşteri cari hesabı bulunamadı.");

            var now = clock.GetUtcNow();
            var transaction = new CariTransaction
            {
                Id = Guid.CreateVersion7(),
                AccountId = cari.Id,
                Type = CariTransactionType.InvoiceCredit,
                TransactionDate = now,
                Description = $"Satış faturası: {invoice.InvoiceNo}",
                Credit = invoice.GrandTotal,
                ReferenceNumber = invoice.InvoiceNo,
                DueDate = invoice.DueDate,
                ReferenceId = invoice.Id,
                CreatedAt = now
            };

            cari.CreditTotal += invoice.GrandTotal;

            invoice.Status = InvoiceStatus.Approved;
            await repository.AddCariTransactionAsync(transaction, ct);
            await repository.SaveAsync(ct);

            if (order is { Status: SalesOrderStatus.Shipped } && await IsFullyInvoicedAsync(order, ct))
            {
                order.Status = SalesOrderStatus.Invoiced;
                await repository.SaveAsync(ct);
            }
            return true;
        }, token);

    private async Task<bool> IsFullyInvoicedAsync(SalesOrder order, CancellationToken token)
    {
        var invoiced = (await repository.ListOrderInvoiceQuantitiesAsync(order.Id, token, approvedOnly: true))
            .GroupBy(line => line.ProductId).ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
        return order.Lines.GroupBy(line => line.ProductId)
            .All(group => invoiced.GetValueOrDefault(group.Key) >= group.Sum(line => line.Quantity));
    }

    private async Task ValidateOrderAsync(SaveSalesOrder dto, CancellationToken token)
    {
        if (dto.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Sipariş en az bir kalem içermelidir.");
        if (dto.RequestedDeliveryDate?.Date < dto.OrderDate.Date)
            throw new ProductionRuleException(ProductionError.InvalidTime, "Teslim tarihi sipariş tarihinden önce olamaz.");
        ValidateText(dto.Notes, 500, "Not");
        await ValidateCustomerAsync(dto.CustomerId, token);
        foreach (var line in dto.Lines)
            await ValidateLineAsync(line.ProductId, line.Quantity, line.UnitPrice, line.DiscountRate, line.VatRate, token);
    }

    private async Task ValidateCustomerAsync(Guid customerId, CancellationToken token)
    {
        if (await repository.GetCustomerAsync(customerId, token) is not { IsActive: true, Type: CompanyType.Customer or CompanyType.Both })
            throw new ProductionRuleException(ProductionError.NotFound, "Aktif müşteri bulunamadı.");
    }

    private async Task ValidateLineAsync(Guid productId, decimal quantity, decimal price, decimal discount, decimal vat, CancellationToken token)
    {
        if (quantity <= 0 || quantity >= 1_000_000_000_000m || decimal.Round(quantity, 6) != quantity
            || price < 0 || price >= 100_000_000_000_000m || decimal.Round(price, 4) != price
            || discount is < 0 or > 1 || decimal.Round(discount, 4) != discount
            || vat is < 0 or > 1 || decimal.Round(vat, 4) != vat)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar, fiyat, iskonto veya KDV geçersiz.");
        if (await repository.GetProductAsync(productId, token) is not { Type: ProductType.Finished })
            throw new ProductionRuleException(ProductionError.NotFound, "Satış kalemi için mamul bulunamadı.");
    }

    private static void ValidateInvoiceQuantities(List<SaveSalesInvoiceLine> lines,
        IEnumerable<(Guid ProductId, decimal Quantity)> limits)
    {
        var totals = limits.GroupBy(line => line.ProductId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.Quantity));
        if (lines.GroupBy(line => line.ProductId)
            .Any(group => group.Sum(line => line.Quantity) > totals.GetValueOrDefault(group.Key)))
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Fatura miktarı, sevk veya sipariş kalemlerinin kalan miktarını aşamaz.");
    }

    private static void ValidateText(string? text, int limit, string field)
    {
        if (text?.Length > limit)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, $"{field} en fazla {limit} karakter olmalı.");
    }
}
