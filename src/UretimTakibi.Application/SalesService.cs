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
    IReadOnlyList<SalesOrderLineDetail> Lines, IReadOnlyList<ShipmentSummary> Shipments);
public record SalesOrderLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal DiscountRate, decimal VatRate,
    decimal ShippedQuantity, decimal LineTotal);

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

    Task<IReadOnlyList<Shipment>> ListShipmentsAsync(Guid? orderId, CancellationToken token);
    Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token);
    Task AddShipmentAsync(Shipment shipment, CancellationToken token);
    Task<int> GetNextShipmentSequenceAsync(DateTimeOffset date, CancellationToken token);

    Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token);
    Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken token);
    Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token);
    Task AddInvoiceAsync(SalesInvoice invoice, CancellationToken token);

    Task<Company?> GetCustomerAsync(Guid id, CancellationToken token);
    Task<Product?> GetProductAsync(Guid id, CancellationToken token);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token);
    Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token);
    Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token);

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
        return new SalesOrderDetail(o.Id, o.OrderNo, o.CustomerId, o.Customer.Title,
            o.OrderDate, o.RequestedDeliveryDate, o.Status, o.Notes,
            o.CreatedBy, o.ApprovedBy, o.ApprovedAt, o.CreatedAt,
            o.Lines.OrderBy(l => l.SortOrder).Select(l => new SalesOrderLineDetail(l.Id, l.ProductId,
                l.Product.Code, l.Product.Name, l.Quantity, l.UnitPrice, l.DiscountRate, l.VatRate,
                l.ShippedQuantity, l.LineTotal)).ToList(),
            shipments.Select(s => new ShipmentSummary(s.Id, s.ShipmentNo, o.OrderNo,
                s.Warehouse.Name, s.ShipmentDate, s.Status, s.Lines.Count)).ToList());
    }

    public async Task<SalesOrder> CreateOrderAsync(SaveSalesOrder dto, string createdBy, CancellationToken token = default)
    {
        if (dto.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş en az bir kalem içermelidir.");

        var customer = await repository.GetCustomerAsync(dto.CustomerId, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Müşteri bulunamadı.");
        if (customer.Type == CompanyType.Supplier)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Tedarikçiye satış siparişi oluşturulamaz.");

        var now = clock.GetUtcNow();
        var seq = await repository.GetNextOrderSequenceAsync(now, token);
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

        await repository.AddOrderAsync(order, token);
        await repository.SaveAsync(token);
        return order;
    }

    public async Task UpdateOrderAsync(Guid id, SaveSalesOrder dto, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş bulunamadı.");
        if (order.Status != SalesOrderStatus.Quote)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sadece teklif durumundaki sipariş düzenlenebilir.");
        if (dto.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş en az bir kalem içermelidir.");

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
    }

    public async Task ConfirmOrderAsync(Guid id, string approvedBy, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş bulunamadı.");
        if (order.Status != SalesOrderStatus.Quote)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sadece teklif durumundaki sipariş onaylanabilir.");
        if (order.CreatedBy == approvedBy)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Kendi oluşturduğunuz siparişi onaylayamazsınız.");

        order.Status = SalesOrderStatus.Confirmed;
        order.ApprovedBy = approvedBy;
        order.ApprovedAt = clock.GetUtcNow();
        await repository.SaveAsync(token);
    }

    public async Task CancelOrderAsync(Guid id, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş bulunamadı.");
        if (order.Status is SalesOrderStatus.Shipped or SalesOrderStatus.Invoiced)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sevk edilmiş veya faturalanmış sipariş iptal edilemez.");

        order.Status = SalesOrderStatus.Cancelled;
        await repository.SaveAsync(token);
    }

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

    public async Task<Shipment> CreateShipmentAsync(SaveShipment dto, string createdBy, CancellationToken token = default)
    {
        if (dto.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sevkiyat en az bir kalem içermelidir.");

        var order = await repository.GetOrderAsync(dto.SalesOrderId, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Sipariş bulunamadı.");
        if (order.Status is SalesOrderStatus.Quote or SalesOrderStatus.Cancelled)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Onaylanmamış veya iptal edilmiş siparişe sevkiyat yapılamaz.");

        var now = clock.GetUtcNow();
        var seq = await repository.GetNextShipmentSequenceAsync(now, token);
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

        await repository.AddShipmentAsync(shipment, token);

        // Stock exit movements
        foreach (var line in shipment.Lines)
        {
            await stockService.CreateMovementAsync(new SaveStockMovement(
                dto.WarehouseId, line.ProductId, StockMovementType.SaleOut,
                line.Quantity, 0, shipmentNo, "Shipment", shipment.Id, $"Sevkiyat: {shipmentNo}"), createdBy, token);
        }

        // Update order line shipped quantities and order status
        foreach (var line in shipment.Lines)
        {
            var orderLine = order.Lines.FirstOrDefault(ol => ol.Id == line.SalesOrderLineId);
            if (orderLine is not null)
                orderLine.ShippedQuantity += line.Quantity;
        }

        var allShipped = order.Lines.All(l => l.ShippedQuantity >= l.Quantity);
        var anyShipped = order.Lines.Any(l => l.ShippedQuantity > 0);
        order.Status = allShipped ? SalesOrderStatus.Shipped : anyShipped ? SalesOrderStatus.PartiallyShipped : order.Status;

        await repository.SaveAsync(token);
        return shipment;
    }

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
        return new SalesInvoiceDetail(i.Id, i.InvoiceNo, i.CustomerId, i.Customer.Title,
            i.SalesOrderId, null, i.ShipmentId, null,
            i.InvoiceDate, i.DueDate, i.Status, i.Notes, i.CreatedBy, i.CreatedAt,
            i.Lines.Select(l => new SalesInvoiceLineDetail(l.Id, l.ProductId,
                l.Product.Code, l.Product.Name, l.Quantity, l.UnitPrice,
                l.DiscountRate, l.VatRate, l.VatAmount, l.LineTotal)).ToList(),
            i.TotalBeforeVat, i.TotalDiscount, i.TotalVat, i.GrandTotal);
    }

    public async Task<SalesInvoice> CreateInvoiceAsync(SaveSalesInvoice dto, string createdBy, CancellationToken token = default)
    {
        if (dto.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Fatura en az bir kalem içermelidir.");

        if (await repository.InvoiceNoExistsAsync(dto.InvoiceNo, token))
            throw new ProductionRuleException(ProductionError.InvalidInput, $"Fatura numarası '{dto.InvoiceNo}' zaten kullanılıyor.");

        var now = clock.GetUtcNow();
        var invoice = new SalesInvoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceNo = dto.InvoiceNo,
            CustomerId = dto.CustomerId,
            SalesOrderId = dto.SalesOrderId,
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

        await repository.AddInvoiceAsync(invoice, token);
        await repository.SaveAsync(token);
        return invoice;
    }

    public async Task ApproveInvoiceAsync(Guid id, CancellationToken token = default)
    {
        var invoice = await repository.GetInvoiceAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Fatura bulunamadı.");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new ProductionRuleException(ProductionError.InvalidInput, "Sadece taslak fatura onaylanabilir.");

        invoice.Status = InvoiceStatus.Approved;

        var cari = await repository.GetCariAccountAsync(invoice.CustomerId, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidInput, "Müşteri cari hesabı bulunamadı.");

        var now = clock.GetUtcNow();
        var transaction = new CariTransaction
        {
            Id = Guid.CreateVersion7(),
            AccountId = cari.Id,
            TransactionDate = now,
            Description = $"Satış faturası: {invoice.InvoiceNo}",
            Credit = invoice.GrandTotal,
            CreatedAt = now
        };

        cari.CreditTotal += invoice.GrandTotal;

        await repository.AddCariTransactionAsync(transaction, token);
        await repository.SaveAsync(token);

        // Update order status to Invoiced if linked
        if (invoice.SalesOrderId is { } orderId)
        {
            var order = await repository.GetOrderAsync(orderId, token);
            if (order is not null && order.Status != SalesOrderStatus.Cancelled)
            {
                order.Status = SalesOrderStatus.Invoiced;
                await repository.SaveAsync(token);
            }
        }
    }
}
