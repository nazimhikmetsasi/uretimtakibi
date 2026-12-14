using UretimTakibi.Domain;

namespace UretimTakibi.Application;

// --- Purchasing DTOs ---
public record SavePurchaseOrder(Guid SupplierId, DateTimeOffset OrderDate, string? Notes, List<SavePurchaseOrderLine> Lines);
public record SavePurchaseOrderLine(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal VatRate);
public record PurchaseOrderSummary(Guid Id, string OrderNo, string SupplierTitle, DateTimeOffset OrderDate,
    PurchaseOrderStatus Status, decimal TotalBeforeVat, int LineCount);
public record PurchaseOrderDetail(Guid Id, string OrderNo, Guid SupplierId, string SupplierTitle,
    DateTimeOffset OrderDate, PurchaseOrderStatus Status, string? Notes,
    string RequestedBy, string? ApprovedBy, DateTimeOffset? ApprovedAt, DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseOrderLineDetail> Lines, IReadOnlyList<GoodsReceiptSummary> Receipts);
public record PurchaseOrderLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal VatRate, decimal ReceivedQuantity, decimal LineTotal);

public record SaveGoodsReceipt(Guid? PurchaseOrderId, Guid WarehouseId, string? DocumentNo,
    QualityCheckStatus QualityStatus, string? QualityNote, List<SaveGoodsReceiptLine> Lines);
public record SaveGoodsReceiptLine(Guid? PurchaseOrderLineId, Guid ProductId, decimal Quantity, decimal UnitPrice);
public record GoodsReceiptSummary(Guid Id, string ReceiptNo, string? OrderNo, string WarehouseName,
    DateTimeOffset ReceiptDate, QualityCheckStatus QualityStatus, int LineCount);
public record GoodsReceiptDetail(Guid Id, string ReceiptNo, Guid? PurchaseOrderId, string? OrderNo,
    Guid WarehouseId, string WarehouseName, DateTimeOffset ReceiptDate, string? DocumentNo,
    QualityCheckStatus QualityStatus, string? QualityNote, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<GoodsReceiptLineDetail> Lines);
public record GoodsReceiptLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal LineTotal);

public record SavePurchaseInvoice(Guid SupplierId, Guid? PurchaseOrderId, Guid? GoodsReceiptId,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, string InvoiceNo, string? Notes,
    List<SavePurchaseInvoiceLine> Lines);
public record SavePurchaseInvoiceLine(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal VatRate);
public record PurchaseInvoiceSummary(Guid Id, string InvoiceNo, string SupplierTitle,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, InvoiceStatus Status, decimal GrandTotal);
public record PurchaseInvoiceDetail(Guid Id, string InvoiceNo, Guid SupplierId, string SupplierTitle,
    Guid? PurchaseOrderId, string? OrderNo, Guid? GoodsReceiptId, string? ReceiptNo,
    DateTimeOffset InvoiceDate, DateTimeOffset DueDate, InvoiceStatus Status, string? Notes,
    string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseInvoiceLineDetail> Lines,
    decimal TotalBeforeVat, decimal TotalVat, decimal GrandTotal);
public record PurchaseInvoiceLineDetail(Guid Id, Guid ProductId, string ProductCode, string ProductName,
    decimal Quantity, decimal UnitPrice, decimal VatRate, decimal VatAmount, decimal LineTotal);

public interface IPurchasingRepository
{
    Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(PurchaseOrderStatus? status, Guid? supplierId, CancellationToken token);
    Task<PurchaseOrder?> GetOrderAsync(Guid id, CancellationToken token);
    Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token);
    Task AddOrderAsync(PurchaseOrder order, CancellationToken token);
    Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token);

    Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken token);
    Task<GoodsReceipt?> GetReceiptAsync(Guid id, CancellationToken token);
    Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token);
    Task<int> GetNextReceiptSequenceAsync(DateTimeOffset date, CancellationToken token);
    Task<bool> OrderHasReceiptsAsync(Guid orderId, CancellationToken token);

    Task<IReadOnlyList<PurchaseInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token);
    Task<PurchaseInvoice?> GetInvoiceAsync(Guid id, CancellationToken token);
    Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token);
    Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token);

    Task<Company?> GetSupplierAsync(Guid id, CancellationToken token);
    Task<Product?> GetProductAsync(Guid id, CancellationToken token);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token);
    Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token);
    Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token);

    Task SaveAsync(CancellationToken token);
}

public sealed class PurchasingService(IPurchasingRepository repository, StockService stockService, TimeProvider clock)
{
    // --- Orders ---

    public async Task<IReadOnlyList<PurchaseOrderSummary>> ListOrdersAsync(
        PurchaseOrderStatus? status = null, Guid? supplierId = null, CancellationToken token = default)
    {
        var orders = await repository.ListOrdersAsync(status, supplierId, token);
        return orders.Select(o => new PurchaseOrderSummary(
            o.Id, o.OrderNo, o.Supplier.Title, o.OrderDate, o.Status,
            o.Lines.Sum(l => l.Quantity * l.UnitPrice), o.Lines.Count)).ToList();
    }

    public async Task<PurchaseOrderDetail> GetOrderAsync(Guid id, CancellationToken token = default)
    {
        var o = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
        var receipts = await repository.ListReceiptsAsync(id, token);
        return new PurchaseOrderDetail(o.Id, o.OrderNo, o.SupplierId, o.Supplier.Title,
            o.OrderDate, o.Status, o.Notes, o.RequestedBy, o.ApprovedBy, o.ApprovedAt, o.CreatedAt,
            o.Lines.OrderBy(l => l.SortOrder).Select(l => new PurchaseOrderLineDetail(
                l.Id, l.ProductId, l.Product.Code, l.Product.Name,
                l.Quantity, l.UnitPrice, l.VatRate, l.ReceivedQuantity,
                l.Quantity * l.UnitPrice)).ToList(),
            receipts.Select(r => new GoodsReceiptSummary(
                r.Id, r.ReceiptNo, o.OrderNo, r.Warehouse.Name,
                r.ReceiptDate, r.QualityStatus, r.Lines.Count)).ToList());
    }

    public async Task<Guid> CreateOrderAsync(SavePurchaseOrder input, string requestedBy, CancellationToken token = default)
    {
        if (input.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "En az bir kalem gerekli.");

        var supplier = await repository.GetSupplierAsync(input.SupplierId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Tedarikçi bulunamadı.");
        if (supplier.Type != CompanyType.Supplier && supplier.Type != CompanyType.Both)
            throw new ProductionRuleException(ProductionError.Conflict, "Firma tedarikçi değil.");

        var seq = await repository.GetNextOrderSequenceAsync(input.OrderDate, token);
        var orderNo = $"SA-{input.OrderDate:yyyyMMdd}-{seq:D4}";

        var order = new PurchaseOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = orderNo,
            SupplierId = input.SupplierId,
            OrderDate = input.OrderDate,
            Notes = input.Notes?.Trim(),
            RequestedBy = requestedBy,
            CreatedAt = clock.GetUtcNow()
        };

        var sort = 0;
        foreach (var line in input.Lines)
        {
            if (line.Quantity <= 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
            if (line.UnitPrice < 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Birim fiyat negatif olamaz.");

            order.Lines.Add(new PurchaseOrderLine
            {
                Id = Guid.CreateVersion7(),
                PurchaseOrderId = order.Id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                VatRate = line.VatRate,
                SortOrder = sort++
            });
        }

        await repository.AddOrderAsync(order, token);
        await repository.SaveAsync(token);
        return order.Id;
    }

    public async Task UpdateOrderAsync(Guid id, SavePurchaseOrder input, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
        if (order.Status != PurchaseOrderStatus.Draft)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece taslak sipariş düzenlenebilir.");
        if (input.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "En az bir kalem gerekli.");

        order.OrderDate = input.OrderDate;
        order.Notes = input.Notes?.Trim();
        order.SupplierId = input.SupplierId;
        order.Lines.Clear();
        var sort = 0;
        foreach (var line in input.Lines)
        {
            if (line.Quantity <= 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
            order.Lines.Add(new PurchaseOrderLine
            {
                Id = Guid.CreateVersion7(),
                PurchaseOrderId = order.Id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                VatRate = line.VatRate,
                SortOrder = sort++
            });
        }
        await repository.SaveAsync(token);
    }

    public async Task ApproveOrderAsync(Guid id, string approvedBy, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
        if (order.Status != PurchaseOrderStatus.Draft)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece taslak sipariş onaylanabilir.");
        if (order.RequestedBy == approvedBy)
            throw new ProductionRuleException(ProductionError.Forbidden, "Siparişi oluşturan kişi onaylayamaz.");

        order.Status = PurchaseOrderStatus.Approved;
        order.ApprovedBy = approvedBy;
        order.ApprovedAt = clock.GetUtcNow();
        await repository.SaveAsync(token);
    }

    public async Task CancelOrderAsync(Guid id, CancellationToken token = default)
    {
        var order = await repository.GetOrderAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
        if (order.Status != PurchaseOrderStatus.Draft && order.Status != PurchaseOrderStatus.Approved)
            throw new ProductionRuleException(ProductionError.Conflict, "Bu durumdaki sipariş iptal edilemez.");
        if (await repository.OrderHasReceiptsAsync(id, token))
            throw new ProductionRuleException(ProductionError.Conflict, "Mal kabul yapılmış sipariş iptal edilemez.");

        order.Status = PurchaseOrderStatus.Cancelled;
        await repository.SaveAsync(token);
    }

    // --- Goods Receipt ---

    public async Task<IReadOnlyList<GoodsReceiptSummary>> ListReceiptsAsync(Guid? orderId = null, CancellationToken token = default)
    {
        var receipts = await repository.ListReceiptsAsync(orderId, token);
        return receipts.Select(r => new GoodsReceiptSummary(
            r.Id, r.ReceiptNo, r.PurchaseOrder?.OrderNo, r.Warehouse.Name,
            r.ReceiptDate, r.QualityStatus, r.Lines.Count)).ToList();
    }

    public async Task<GoodsReceiptDetail> GetReceiptAsync(Guid id, CancellationToken token = default)
    {
        var r = await repository.GetReceiptAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Mal kabul bulunamadı.");
        return new GoodsReceiptDetail(r.Id, r.ReceiptNo, r.PurchaseOrderId, r.PurchaseOrder?.OrderNo,
            r.WarehouseId, r.Warehouse.Name, r.ReceiptDate, r.DocumentNo,
            r.QualityStatus, r.QualityNote, r.CreatedBy, r.CreatedAt,
            r.Lines.Select(l => new GoodsReceiptLineDetail(
                l.Id, l.ProductId, l.Product.Code, l.Product.Name,
                l.Quantity, l.UnitPrice, l.Quantity * l.UnitPrice)).ToList());
    }

    public async Task<Guid> CreateReceiptAsync(SaveGoodsReceipt input, string createdBy, CancellationToken token = default)
    {
        if (input.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "En az bir kalem gerekli.");

        PurchaseOrder? order = null;
        if (input.PurchaseOrderId.HasValue)
        {
            order = await repository.GetOrderAsync(input.PurchaseOrderId.Value, token)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Sipariş bulunamadı.");
            if (order.Status != PurchaseOrderStatus.Approved && order.Status != PurchaseOrderStatus.PartiallyReceived)
                throw new ProductionRuleException(ProductionError.Conflict, "Sadece onaylı siparişe mal kabul yapılabilir.");
        }

        var warehouse = await repository.GetWarehouseAsync(input.WarehouseId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Depo bulunamadı.");

        var now = clock.GetUtcNow();
        var seq = await repository.GetNextReceiptSequenceAsync(now, token);
        var receiptNo = $"MK-{now:yyyyMMdd}-{seq:D4}";

        var receipt = new GoodsReceipt
        {
            Id = Guid.CreateVersion7(),
            ReceiptNo = receiptNo,
            PurchaseOrderId = input.PurchaseOrderId,
            WarehouseId = input.WarehouseId,
            ReceiptDate = now,
            DocumentNo = input.DocumentNo?.Trim(),
            QualityStatus = input.QualityStatus,
            QualityNote = input.QualityNote?.Trim(),
            CreatedBy = createdBy,
            CreatedAt = now
        };

        foreach (var line in input.Lines)
        {
            if (line.Quantity <= 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
            receipt.Lines.Add(new GoodsReceiptLine
            {
                Id = Guid.CreateVersion7(),
                GoodsReceiptId = receipt.Id,
                PurchaseOrderLineId = line.PurchaseOrderLineId,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            });
        }

        await repository.AddReceiptAsync(receipt, token);

        if (input.QualityStatus != QualityCheckStatus.Rejected)
        {
            foreach (var line in receipt.Lines)
            {
                await stockService.CreateMovementAsync(new SaveStockMovement(
                    input.WarehouseId, line.ProductId, StockMovementType.PurchaseIn,
                    line.Quantity, line.UnitPrice, receipt.ReceiptNo,
                    "GoodsReceipt", receipt.Id, null), createdBy, token);
            }
        }

        if (order is not null)
        {
            foreach (var line in receipt.Lines.Where(l => l.PurchaseOrderLineId.HasValue))
            {
                var orderLine = order.Lines.FirstOrDefault(ol => ol.Id == line.PurchaseOrderLineId!.Value);
                if (orderLine is not null)
                    orderLine.ReceivedQuantity += line.Quantity;
            }

            var allComplete = order.Lines.All(l => l.ReceivedQuantity >= l.Quantity);
            var anyReceived = order.Lines.Any(l => l.ReceivedQuantity > 0);
            order.Status = allComplete ? PurchaseOrderStatus.Completed
                         : anyReceived ? PurchaseOrderStatus.PartiallyReceived
                         : order.Status;
        }

        await repository.SaveAsync(token);
        return receipt.Id;
    }

    // --- Invoice ---

    public async Task<IReadOnlyList<PurchaseInvoiceSummary>> ListInvoicesAsync(
        InvoiceStatus? status = null, CancellationToken token = default)
    {
        var invoices = await repository.ListInvoicesAsync(status, token);
        return invoices.Select(i => new PurchaseInvoiceSummary(
            i.Id, i.InvoiceNo, i.Supplier.Title, i.InvoiceDate, i.DueDate,
            i.Status, i.GrandTotal)).ToList();
    }

    public async Task<PurchaseInvoiceDetail> GetInvoiceAsync(Guid id, CancellationToken token = default)
    {
        var i = await repository.GetInvoiceAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Fatura bulunamadı.");
        return new PurchaseInvoiceDetail(i.Id, i.InvoiceNo, i.SupplierId, i.Supplier.Title,
            i.PurchaseOrderId, null, i.GoodsReceiptId, null,
            i.InvoiceDate, i.DueDate, i.Status, i.Notes, i.CreatedBy, i.CreatedAt,
            i.Lines.Select(l => new PurchaseInvoiceLineDetail(
                l.Id, l.ProductId, l.Product.Code, l.Product.Name,
                l.Quantity, l.UnitPrice, l.VatRate, l.VatAmount, l.LineTotal)).ToList(),
            i.TotalBeforeVat, i.TotalVat, i.GrandTotal);
    }

    public async Task<Guid> CreateInvoiceAsync(SavePurchaseInvoice input, string createdBy, CancellationToken token = default)
    {
        if (input.Lines.Count == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "En az bir kalem gerekli.");
        if (await repository.InvoiceNoExistsAsync(input.InvoiceNo, token))
            throw new ProductionRuleException(ProductionError.Conflict, "Bu fatura numarası zaten kullanılıyor.");

        var supplier = await repository.GetSupplierAsync(input.SupplierId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Tedarikçi bulunamadı.");

        var invoice = new PurchaseInvoice
        {
            Id = Guid.CreateVersion7(),
            InvoiceNo = input.InvoiceNo.Trim(),
            SupplierId = input.SupplierId,
            PurchaseOrderId = input.PurchaseOrderId,
            GoodsReceiptId = input.GoodsReceiptId,
            InvoiceDate = input.InvoiceDate,
            DueDate = input.DueDate,
            Notes = input.Notes?.Trim(),
            CreatedBy = createdBy,
            CreatedAt = clock.GetUtcNow()
        };

        foreach (var line in input.Lines)
        {
            if (line.Quantity <= 0)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Miktar sıfırdan büyük olmalı.");
            invoice.Lines.Add(new PurchaseInvoiceLine
            {
                Id = Guid.CreateVersion7(),
                PurchaseInvoiceId = invoice.Id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                VatRate = line.VatRate
            });
        }

        await repository.AddInvoiceAsync(invoice, token);
        await repository.SaveAsync(token);
        return invoice.Id;
    }

    public async Task ApproveInvoiceAsync(Guid id, CancellationToken token = default)
    {
        var invoice = await repository.GetInvoiceAsync(id, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Fatura bulunamadı.");
        if (invoice.Status != InvoiceStatus.Draft)
            throw new ProductionRuleException(ProductionError.Conflict, "Sadece taslak fatura onaylanabilir.");

        invoice.Status = InvoiceStatus.Approved;

        var account = await repository.GetCariAccountAsync(invoice.SupplierId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Cari hesap bulunamadı.");

        var transaction = new CariTransaction
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            Type = CariTransactionType.InvoiceDebit,
            Description = $"Satın alma faturası {invoice.InvoiceNo}",
            Debit = invoice.GrandTotal,
            Credit = 0,
            TransactionDate = clock.GetUtcNow(),
            DueDate = invoice.DueDate,
            ReferenceNumber = invoice.InvoiceNo,
            ReferenceId = invoice.Id,
            CreatedAt = clock.GetUtcNow()
        };

        account.DebitTotal += invoice.GrandTotal;
        await repository.AddCariTransactionAsync(transaction, token);
        await repository.SaveAsync(token);
    }
}
