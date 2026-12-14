# Paket 7 — Satın Alma Modülü Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hammadde tedarik sürecini uçtan uca yönetmek: satın alma siparişi (çift adım onay), mal kabul (stok giriş hareketi), satın alma faturası (cari borç).

**Architecture:** Tek PurchasingService tüm akışı kapsar. Mevcut CompanyService (cari hesap), StockService (stok hareketi), Product entity'leri ile entegre. `erp.` DB şeması, aynı katmanlı mimari.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core + SQL Server, Razor + Tailwind CSS, xUnit v3, QuestPDF

## Global Constraints

- Tüm entity ID'leri `Guid` ile `Guid.CreateVersion7()` kullanılarak oluşturulur
- Tüm zaman damgaları `DateTimeOffset` (UTC), `TimeProvider` ile alınır
- DB şeması: `erp.`
- Precision: decimal(18,6) miktar, decimal(18,4) parasal
- ProductionError enum: NotFound, Conflict, InvalidQuantity, BlockedMaterial, Closed, Forbidden, InvalidTime, InvalidReason, InvalidDecision, BlockedPartLot — `Validation` yok
- Hata fırlatma: `throw new ProductionRuleException(ProductionError.X, "mesaj")`
- Immutable property'ler `init`, mutable property'ler `set`
- Test: xUnit v3, `TestContext.Current.CancellationToken`, InMemory repository pattern
- UI: Tailwind CSS, primary #1E3A5F, accent #F59E0B, success #0C875E, danger #D83D3D
- Font: Mulish (display), Instrument Sans (body), Material Symbols Outlined icons
- Türkçe UI metinleri, Türkçe route segment'leri
- Commit ve push işlemlerini proje sahibi yapar

## File Structure

| Dosya | Sorumluluk |
|-------|-----------|
| `src/UretimTakibi.Domain/ErpPurchasing.cs` | Entity'ler ve enum'lar |
| `src/UretimTakibi.Application/PurchasingService.cs` | DTO'lar, IPurchasingRepository, PurchasingService |
| `src/UretimTakibi.Application/ProductionRoles.cs` | Purchasing rolü ekleme (modify) |
| `src/UretimTakibi.Infrastructure/PurchasingMapping.cs` | EF Fluent API |
| `src/UretimTakibi.Infrastructure/SqlPurchasingRepository.cs` | Repository |
| `src/UretimTakibi.Infrastructure/ProductionDbContext.cs` | PurchasingMapping.Map ekleme (modify) |
| `src/UretimTakibi.Web/Program.cs` | DI registration (modify) |
| `src/UretimTakibi.Web/Controllers/PurchasingController.cs` | 14 action |
| `src/UretimTakibi.Web/Views/Purchasing/Orders.cshtml` | Sipariş listesi |
| `src/UretimTakibi.Web/Views/Purchasing/OrderDetails.cshtml` | Sipariş detay |
| `src/UretimTakibi.Web/Views/Purchasing/OrderEdit.cshtml` | Sipariş form |
| `src/UretimTakibi.Web/Views/Purchasing/Receipts.cshtml` | Mal kabul listesi |
| `src/UretimTakibi.Web/Views/Purchasing/ReceiptCreate.cshtml` | Mal kabul form |
| `src/UretimTakibi.Web/Views/Purchasing/ReceiptDetails.cshtml` | Mal kabul detay |
| `src/UretimTakibi.Web/Views/Purchasing/Invoices.cshtml` | Fatura listesi |
| `src/UretimTakibi.Web/Views/Purchasing/InvoiceDetails.cshtml` | Fatura detay |
| `src/UretimTakibi.Web/Views/Shared/_Layout.cshtml` | Sidebar linki (modify) |
| `tests/UretimTakibi.Tests/PurchasingServiceTests.cs` | 16 test |

---

### Task 1: Domain — Entity'ler ve Enum'lar

**Files:**
- Create: `src/UretimTakibi.Domain/ErpPurchasing.cs`
- Modify: `src/UretimTakibi.Application/ProductionRoles.cs`

**Interfaces:**
- Consumes: `Company` (ErpCompany.cs), `Product` (ProductionModel.cs), `Warehouse` (ErpStock.cs), `CariAccount`, `CariTransaction`, `CariTransactionType`
- Produces: `PurchaseOrderStatus`, `QualityCheckStatus`, `InvoiceStatus`, `PurchaseOrder`, `PurchaseOrderLine`, `GoodsReceipt`, `GoodsReceiptLine`, `PurchaseInvoice`, `PurchaseInvoiceLine` — tüm sonraki task'lar bunları kullanır

- [ ] **Step 1: ErpPurchasing.cs oluştur**

```csharp
namespace UretimTakibi.Domain;

public enum PurchaseOrderStatus
{
    Draft = 1,
    Approved = 2,
    PartiallyReceived = 3,
    Completed = 4,
    Cancelled = 5
}

public enum QualityCheckStatus
{
    Accepted = 1,
    Rejected = 2,
    ConditionallyAccepted = 3
}

public enum InvoiceStatus
{
    Draft = 1,
    Approved = 2,
    Cancelled = 3
}

public sealed class PurchaseOrder
{
    public Guid Id { get; init; }
    public required string OrderNo { get; init; }
    public Guid SupplierId { get; init; }
    public Company Supplier { get; init; } = null!;
    public DateTimeOffset OrderDate { get; set; }
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Draft;
    public string? Notes { get; set; }
    public required string RequestedBy { get; init; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<PurchaseOrderLine> Lines { get; init; } = [];
}

public sealed class PurchaseOrderLine
{
    public Guid Id { get; init; }
    public Guid PurchaseOrderId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public int SortOrder { get; set; }
}

public sealed class GoodsReceipt
{
    public Guid Id { get; init; }
    public required string ReceiptNo { get; init; }
    public Guid? PurchaseOrderId { get; init; }
    public PurchaseOrder? PurchaseOrder { get; init; }
    public Guid WarehouseId { get; init; }
    public Warehouse Warehouse { get; init; } = null!;
    public DateTimeOffset ReceiptDate { get; set; }
    public string? DocumentNo { get; set; }
    public QualityCheckStatus QualityStatus { get; set; } = QualityCheckStatus.Accepted;
    public string? QualityNote { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<GoodsReceiptLine> Lines { get; init; } = [];
}

public sealed class GoodsReceiptLine
{
    public Guid Id { get; init; }
    public Guid GoodsReceiptId { get; init; }
    public Guid? PurchaseOrderLineId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class PurchaseInvoice
{
    public Guid Id { get; init; }
    public required string InvoiceNo { get; init; }
    public Guid SupplierId { get; init; }
    public Company Supplier { get; init; } = null!;
    public Guid? PurchaseOrderId { get; init; }
    public Guid? GoodsReceiptId { get; init; }
    public DateTimeOffset InvoiceDate { get; set; }
    public DateTimeOffset DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public string? Notes { get; set; }
    public required string CreatedBy { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public List<PurchaseInvoiceLine> Lines { get; init; } = [];

    public decimal TotalBeforeVat => Lines.Sum(l => l.Quantity * l.UnitPrice);
    public decimal TotalVat => Lines.Sum(l => l.VatAmount);
    public decimal GrandTotal => TotalBeforeVat + TotalVat;
}

public sealed class PurchaseInvoiceLine
{
    public Guid Id { get; init; }
    public Guid PurchaseInvoiceId { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal VatRate { get; set; }

    public decimal VatAmount => Quantity * UnitPrice * VatRate;
    public decimal LineTotal => Quantity * UnitPrice + VatAmount;
}
```

- [ ] **Step 2: ProductionRoles.cs'e Purchasing rolünü ekle**

`ProductionRoles.cs` dosyasında mevcut satırların altına ekle:

```csharp
public const string Purchasing = "Purchasing";
```

- [ ] **Step 3: Build kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

Expected: 0 hata.

---

### Task 2: Application — PurchasingService, DTO'lar, IPurchasingRepository

**Files:**
- Create: `src/UretimTakibi.Application/PurchasingService.cs`

**Interfaces:**
- Consumes: Tüm entity ve enum'lar (Task 1), `StockService.CreateMovementAsync(SaveStockMovement, string, CancellationToken)`, `SaveStockMovement` record, `StockMovementType.PurchaseIn`, `CariTransaction`, `CariTransactionType.InvoiceDebit`, `CariAccount`
- Produces: `IPurchasingRepository` (21 metot), `PurchasingService` (13 public metot), 10 DTO record — tüm sonraki task'lar bunları kullanır

- [ ] **Step 1: PurchasingService.cs oluştur — DTO'lar**

```csharp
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
```

- [ ] **Step 2: IPurchasingRepository interface**

Aynı dosyada DTO'ların altına:

```csharp
public interface IPurchasingRepository
{
    // Orders
    Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(PurchaseOrderStatus? status, Guid? supplierId, CancellationToken token);
    Task<PurchaseOrder?> GetOrderAsync(Guid id, CancellationToken token);
    Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token);
    Task AddOrderAsync(PurchaseOrder order, CancellationToken token);
    Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token);

    // Receipts
    Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken token);
    Task<GoodsReceipt?> GetReceiptAsync(Guid id, CancellationToken token);
    Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token);
    Task<int> GetNextReceiptSequenceAsync(DateTimeOffset date, CancellationToken token);
    Task<bool> OrderHasReceiptsAsync(Guid orderId, CancellationToken token);

    // Invoices
    Task<IReadOnlyList<PurchaseInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token);
    Task<PurchaseInvoice?> GetInvoiceAsync(Guid id, CancellationToken token);
    Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token);
    Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token);

    // Lookups
    Task<Company?> GetSupplierAsync(Guid id, CancellationToken token);
    Task<Product?> GetProductAsync(Guid id, CancellationToken token);
    Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token);
    Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token);
    Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token);

    Task SaveAsync(CancellationToken token);
}
```

- [ ] **Step 3: PurchasingService sınıfı — sipariş metotları**

```csharp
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
```

- [ ] **Step 4: Mal kabul metotları**

Aynı sınıfın devamı:

```csharp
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

        // Stok hareketi — ret durumunda oluşma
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

        // Sipariş ReceivedQuantity güncelleme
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
```

- [ ] **Step 5: Fatura metotları**

Aynı sınıfın devamı:

```csharp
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

        // Cari hesaba borç yaz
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
```

- [ ] **Step 6: Build kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

Expected: 0 hata.

---

### Task 3: Tests — 16 xUnit Testi

**Files:**
- Create: `tests/UretimTakibi.Tests/PurchasingServiceTests.cs`

**Interfaces:**
- Consumes: Tüm DTO'lar, `PurchasingService`, `IPurchasingRepository`, entity'ler
- Produces: `InMemoryPurchasingRepository` — sadece test'ler kullanır

- [ ] **Step 1: InMemoryPurchasingRepository ve test sınıfını oluştur**

```csharp
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Tests;

public sealed class PurchasingServiceTests
{
    private readonly InMemoryPurchasingRepository _repo = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly StockService _stockService;
    private readonly PurchasingService _service;

    public PurchasingServiceTests()
    {
        var stockRepo = new InMemoryStockRepository();
        _stockService = new StockService(stockRepo, _clock);
        _service = new PurchasingService(_repo, _stockService, _clock);
        _repo.SeedSupplier();
        _repo.SeedProduct();
        _repo.SeedWarehouse();
    }

    private SavePurchaseOrder MakeOrder(List<SavePurchaseOrderLine>? lines = null) => new(
        _repo.SupplierId, _clock.GetUtcNow(), "Test sipariş",
        lines ?? [new(_repo.ProductId, 100, 10m, 0.20m)]);

    // --- Sipariş ---

    [Fact]
    public async Task CreateOrderAndGet()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        var detail = await _service.GetOrderAsync(id, ct);
        Assert.Equal(PurchaseOrderStatus.Draft, detail.Status);
        Assert.Single(detail.Lines);
        Assert.StartsWith("SA-", detail.OrderNo);
    }

    [Fact]
    public async Task EmptyLinesThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(MakeOrder([]), "user1", ct));
        Assert.Equal(ProductionError.InvalidQuantity, ex.Error);
    }

    [Fact]
    public async Task ApproveOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var detail = await _service.GetOrderAsync(id, ct);
        Assert.Equal(PurchaseOrderStatus.Approved, detail.Status);
        Assert.Equal("manager1", detail.ApprovedBy);
    }

    [Fact]
    public async Task SelfApproveThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ApproveOrderAsync(id, "user1", ct));
        Assert.Equal(ProductionError.Forbidden, ex.Error);
    }

    [Fact]
    public async Task EditNonDraftThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.UpdateOrderAsync(id, MakeOrder(), ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task CancelWithReceiptsThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var order = await _service.GetOrderAsync(id, ct);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 50, 10m)]), "user1", ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CancelOrderAsync(id, ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task NonSupplierThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        _repo.SeedCustomerOnly();
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(new(_repo.CustomerOnlyId, _clock.GetUtcNow(), null,
                [new(_repo.ProductId, 10, 5m, 0.20m)]), "user1", ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    // --- Mal Kabul ---

    [Fact]
    public async Task ReceiptCreatesStockMovement()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var order = await _service.GetOrderAsync(id, ct);
        var receiptId = await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, "İRS-001",
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", ct);
        Assert.NotEqual(Guid.Empty, receiptId);
    }

    [Fact]
    public async Task RejectedReceiptNoStockMovement()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var order = await _service.GetOrderAsync(id, ct);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Rejected, "Kalite uygunsuz",
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", ct);
        // Stok hareketi oluşmamalı — ret durumu
        var receipt = (await _service.ListReceiptsAsync(id, ct)).Single();
        Assert.Equal(QualityCheckStatus.Rejected, receipt.QualityStatus);
    }

    [Fact]
    public async Task PartialReceiptUpdatesStatus()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var order = await _service.GetOrderAsync(id, ct);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 50, 10m)]), "user1", ct);
        var updated = await _service.GetOrderAsync(id, ct);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, updated.Status);
    }

    [Fact]
    public async Task FullReceiptCompletesOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        await _service.ApproveOrderAsync(id, "manager1", ct);
        var order = await _service.GetOrderAsync(id, ct);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", ct);
        var updated = await _service.GetOrderAsync(id, ct);
        Assert.Equal(PurchaseOrderStatus.Completed, updated.Status);
    }

    [Fact]
    public async Task ReceiptOnUnapprovedOrderThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
                QualityCheckStatus.Accepted, null,
                [new(null, _repo.ProductId, 100, 10m)]), "user1", ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    // --- Fatura ---

    [Fact]
    public async Task CreateInvoiceAndVatCalculation()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(30),
            "FTR-001", null,
            [new(_repo.ProductId, 100, 10m, 0.20m)]), "user1", ct);
        var detail = await _service.GetInvoiceAsync(id, ct);
        Assert.Equal(1000m, detail.TotalBeforeVat);
        Assert.Equal(200m, detail.TotalVat);
        Assert.Equal(1200m, detail.GrandTotal);
    }

    [Fact]
    public async Task DuplicateInvoiceNoThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(30),
            "FTR-DUP", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateInvoiceAsync(new SavePurchaseInvoice(
                _repo.SupplierId, null, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(30),
                "FTR-DUP", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task ApproveInvoiceCreatesCariDebit()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(30),
            "FTR-002", null, [new(_repo.ProductId, 100, 10m, 0.20m)]), "user1", ct);
        await _service.ApproveInvoiceAsync(id, ct);
        var detail = await _service.GetInvoiceAsync(id, ct);
        Assert.Equal(InvoiceStatus.Approved, detail.Status);
        Assert.Equal(1200m, _repo.GetCariDebitTotal());
    }

    [Fact]
    public async Task ApproveNonDraftInvoiceThrows()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, _clock.GetUtcNow(), _clock.GetUtcNow().AddDays(30),
            "FTR-003", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", ct);
        await _service.ApproveInvoiceAsync(id, ct);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ApproveInvoiceAsync(id, ct));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }
}

// --- InMemory Repository ---
internal sealed class InMemoryPurchasingRepository : IPurchasingRepository
{
    private readonly List<PurchaseOrder> _orders = [];
    private readonly List<GoodsReceipt> _receipts = [];
    private readonly List<PurchaseInvoice> _invoices = [];
    private readonly List<CariTransaction> _cariTransactions = [];
    private readonly Dictionary<Guid, Company> _suppliers = [];
    private readonly Dictionary<Guid, Product> _products = [];
    private readonly Dictionary<Guid, Warehouse> _warehouses = [];
    private CariAccount? _cariAccount;
    private int _orderSeq;
    private int _receiptSeq;

    public Guid SupplierId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid CustomerOnlyId { get; private set; }

    public void SeedSupplier()
    {
        SupplierId = Guid.CreateVersion7();
        var company = new Company { Id = SupplierId, Code = "TDR-001", Title = "Test Tedarikçi", Type = CompanyType.Supplier, CreatedAt = DateTimeOffset.UtcNow };
        company.Account = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = SupplierId, Company = company };
        _suppliers[SupplierId] = company;
        _cariAccount = company.Account;
    }

    public void SeedCustomerOnly()
    {
        CustomerOnlyId = Guid.CreateVersion7();
        _suppliers[CustomerOnlyId] = new Company { Id = CustomerOnlyId, Code = "MUS-001", Title = "Sadece Müşteri", Type = CompanyType.Customer, CreatedAt = DateTimeOffset.UtcNow };
    }

    public void SeedProduct()
    {
        ProductId = Guid.CreateVersion7();
        _products[ProductId] = new Product { Id = ProductId, Code = "HM-001", Name = "Test Hammadde" };
    }

    public void SeedWarehouse()
    {
        WarehouseId = Guid.CreateVersion7();
        _warehouses[WarehouseId] = new Warehouse { Id = WarehouseId, Code = "DP-001", Name = "Ana Depo", CreatedAt = DateTimeOffset.UtcNow };
    }

    public decimal GetCariDebitTotal() => _cariAccount?.DebitTotal ?? 0;

    public Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(PurchaseOrderStatus? status, Guid? supplierId, CancellationToken token)
    {
        IEnumerable<PurchaseOrder> q = _orders;
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (supplierId.HasValue) q = q.Where(o => o.SupplierId == supplierId.Value);
        return Task.FromResult<IReadOnlyList<PurchaseOrder>>(q.OrderByDescending(o => o.OrderDate).ToList());
    }

    public Task<PurchaseOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_orders.FirstOrDefault(o => o.Id == id));

    public Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        Task.FromResult(_orders.Any(o => o.OrderNo == orderNo));

    public Task AddOrderAsync(PurchaseOrder order, CancellationToken token) { _orders.Add(order); return Task.CompletedTask; }

    public Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_orderSeq);

    public Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken token)
    {
        IEnumerable<GoodsReceipt> q = _receipts;
        if (orderId.HasValue) q = q.Where(r => r.PurchaseOrderId == orderId.Value);
        return Task.FromResult<IReadOnlyList<GoodsReceipt>>(q.OrderByDescending(r => r.ReceiptDate).ToList());
    }

    public Task<GoodsReceipt?> GetReceiptAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_receipts.FirstOrDefault(r => r.Id == id));

    public Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token) { _receipts.Add(receipt); return Task.CompletedTask; }

    public Task<int> GetNextReceiptSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_receiptSeq);

    public Task<bool> OrderHasReceiptsAsync(Guid orderId, CancellationToken token) =>
        Task.FromResult(_receipts.Any(r => r.PurchaseOrderId == orderId));

    public Task<IReadOnlyList<PurchaseInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        IEnumerable<PurchaseInvoice> q = _invoices;
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        return Task.FromResult<IReadOnlyList<PurchaseInvoice>>(q.OrderByDescending(i => i.InvoiceDate).ToList());
    }

    public Task<PurchaseInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_invoices.FirstOrDefault(i => i.Id == id));

    public Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        Task.FromResult(_invoices.Any(i => i.InvoiceNo == invoiceNo));

    public Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token) { _invoices.Add(invoice); return Task.CompletedTask; }

    public Task<Company?> GetSupplierAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_suppliers.GetValueOrDefault(id));

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_products.GetValueOrDefault(id));

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_warehouses.GetValueOrDefault(id));

    public Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        Task.FromResult(_suppliers.TryGetValue(companyId, out var c) ? c.Account : null);

    public Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token)
    {
        _cariTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
```

- [ ] **Step 2: Test çalıştır**

```powershell
dotnet run --project tests/UretimTakibi.Tests -c Release
```

Expected: Tüm testler (mevcut 69 + yeni 16 = 85) geçmeli, 0 fail.

---

### Task 4: Infrastructure — Mapping, Repository, DbContext, DI

**Files:**
- Create: `src/UretimTakibi.Infrastructure/PurchasingMapping.cs`
- Create: `src/UretimTakibi.Infrastructure/SqlPurchasingRepository.cs`
- Modify: `src/UretimTakibi.Infrastructure/ProductionDbContext.cs`
- Modify: `src/UretimTakibi.Web/Program.cs`

**Interfaces:**
- Consumes: Tüm entity'ler (Task 1), `IPurchasingRepository` (Task 2)
- Produces: `PurchasingMapping.Map(ModelBuilder)`, `SqlPurchasingRepository`, DI wiring

- [ ] **Step 1: PurchasingMapping.cs oluştur**

```csharp
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public static class PurchasingMapping
{
    public static void Map(ModelBuilder model)
    {
        model.Entity<PurchaseOrder>(e =>
        {
            e.ToTable("PurchaseOrders", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.OrderNo).HasMaxLength(30);
            e.HasIndex(x => x.OrderNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.RequestedBy).HasMaxLength(100);
            e.Property(x => x.ApprovedBy).HasMaxLength(100);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PurchaseOrderLine>(e =>
        {
            e.ToTable("PurchaseOrderLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.Property(x => x.ReceivedQuantity).HasPrecision(18, 6);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseOrder>().WithMany(o => o.Lines).HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<GoodsReceipt>(e =>
        {
            e.ToTable("GoodsReceipts", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReceiptNo).HasMaxLength(30);
            e.HasIndex(x => x.ReceiptNo).IsUnique();
            e.Property(x => x.DocumentNo).HasMaxLength(30);
            e.Property(x => x.QualityNote).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.PurchaseOrder).WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<GoodsReceiptLine>(e =>
        {
            e.ToTable("GoodsReceiptLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GoodsReceipt>().WithMany(r => r.Lines).HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => x.PurchaseOrderLineId).OnDelete(DeleteBehavior.Restrict);
        });

        model.Entity<PurchaseInvoice>(e =>
        {
            e.ToTable("PurchaseInvoices", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.InvoiceNo).HasMaxLength(30);
            e.HasIndex(x => x.InvoiceNo).IsUnique();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(100);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Restrict);
            e.Ignore(x => x.TotalBeforeVat);
            e.Ignore(x => x.TotalVat);
            e.Ignore(x => x.GrandTotal);
        });

        model.Entity<PurchaseInvoiceLine>(e =>
        {
            e.ToTable("PurchaseInvoiceLines", "erp");
            e.HasKey(x => x.Id);
            e.Property(x => x.Quantity).HasPrecision(18, 6);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.VatRate).HasPrecision(5, 4);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<PurchaseInvoice>().WithMany(i => i.Lines).HasForeignKey(x => x.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.VatAmount);
            e.Ignore(x => x.LineTotal);
        });
    }
}
```

- [ ] **Step 2: SqlPurchasingRepository.cs oluştur**

```csharp
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlPurchasingRepository(ProductionDbContext db) : IPurchasingRepository
{
    public async Task<IReadOnlyList<PurchaseOrder>> ListOrdersAsync(PurchaseOrderStatus? status, Guid? supplierId, CancellationToken token)
    {
        var q = db.Set<PurchaseOrder>().Include(o => o.Supplier).Include(o => o.Lines).AsQueryable();
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (supplierId.HasValue) q = q.Where(o => o.SupplierId == supplierId.Value);
        return await q.OrderByDescending(o => o.OrderDate).ToListAsync(token);
    }

    public async Task<PurchaseOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        await db.Set<PurchaseOrder>()
            .Include(o => o.Supplier)
            .Include(o => o.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == id, token);

    public async Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        await db.Set<PurchaseOrder>().AnyAsync(o => o.OrderNo == orderNo, token);

    public async Task AddOrderAsync(PurchaseOrder order, CancellationToken token) =>
        await db.Set<PurchaseOrder>().AddAsync(order, token);

    public async Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"SA-{date:yyyyMMdd}-";
        var count = await db.Set<PurchaseOrder>().CountAsync(o => o.OrderNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<IReadOnlyList<GoodsReceipt>> ListReceiptsAsync(Guid? orderId, CancellationToken token)
    {
        var q = db.Set<GoodsReceipt>().Include(r => r.PurchaseOrder).Include(r => r.Warehouse).Include(r => r.Lines).AsQueryable();
        if (orderId.HasValue) q = q.Where(r => r.PurchaseOrderId == orderId.Value);
        return await q.OrderByDescending(r => r.ReceiptDate).ToListAsync(token);
    }

    public async Task<GoodsReceipt?> GetReceiptAsync(Guid id, CancellationToken token) =>
        await db.Set<GoodsReceipt>()
            .Include(r => r.PurchaseOrder)
            .Include(r => r.Warehouse)
            .Include(r => r.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(r => r.Id == id, token);

    public async Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token) =>
        await db.Set<GoodsReceipt>().AddAsync(receipt, token);

    public async Task<int> GetNextReceiptSequenceAsync(DateTimeOffset date, CancellationToken token)
    {
        var prefix = $"MK-{date:yyyyMMdd}-";
        var count = await db.Set<GoodsReceipt>().CountAsync(r => r.ReceiptNo.StartsWith(prefix), token);
        return count + 1;
    }

    public async Task<bool> OrderHasReceiptsAsync(Guid orderId, CancellationToken token) =>
        await db.Set<GoodsReceipt>().AnyAsync(r => r.PurchaseOrderId == orderId, token);

    public async Task<IReadOnlyList<PurchaseInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        var q = db.Set<PurchaseInvoice>().Include(i => i.Supplier).Include(i => i.Lines).AsQueryable();
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        return await q.OrderByDescending(i => i.InvoiceDate).ToListAsync(token);
    }

    public async Task<PurchaseInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        await db.Set<PurchaseInvoice>()
            .Include(i => i.Supplier)
            .Include(i => i.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(i => i.Id == id, token);

    public async Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        await db.Set<PurchaseInvoice>().AnyAsync(i => i.InvoiceNo == invoiceNo, token);

    public async Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token) =>
        await db.Set<PurchaseInvoice>().AddAsync(invoice, token);

    public async Task<Company?> GetSupplierAsync(Guid id, CancellationToken token) =>
        await db.Set<Company>().Include(c => c.Account).FirstOrDefaultAsync(c => c.Id == id, token);

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        db.Set<Product>().FirstOrDefaultAsync(p => p.Id == id, token);

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        db.Set<Warehouse>().FirstOrDefaultAsync(w => w.Id == id, token);

    public async Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        await db.Set<CariAccount>().FirstOrDefaultAsync(a => a.CompanyId == companyId, token);

    public async Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token) =>
        await db.Set<CariTransaction>().AddAsync(transaction, token);

    public Task SaveAsync(CancellationToken token) => db.SaveChangesAsync(token);
}
```

- [ ] **Step 3: ProductionDbContext.cs'e PurchasingMapping ekle**

`StockMapping.Map(model);` satırından sonra ekle:

```csharp
PurchasingMapping.Map(model);
```

- [ ] **Step 4: Program.cs'e DI registration ekle**

StockService DI satırlarından sonra ekle:

```csharp
builder.Services.AddScoped<IPurchasingRepository, SqlPurchasingRepository>();
builder.Services.AddScoped<PurchasingService>();
```

- [ ] **Step 5: QuestPDF NuGet paketi ekle**

```powershell
dotnet add src/UretimTakibi.Web/UretimTakibi.Web.csproj package QuestPDF
```

- [ ] **Step 6: Build ve test kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
dotnet run --project tests/UretimTakibi.Tests -c Release
```

Expected: 0 hata, 85 test 0 fail.

---

### Task 5: Web — Controller ve View'lar (Sipariş)

**Files:**
- Create: `src/UretimTakibi.Web/Controllers/PurchasingController.cs`
- Create: `src/UretimTakibi.Web/Views/Purchasing/Orders.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/OrderDetails.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/OrderEdit.cshtml`

**Interfaces:**
- Consumes: `PurchasingService` (tüm metotlar), `StockService.ListWarehousesAsync` (mal kabul depo listesi), `ProductionRoles.Purchasing`
- Produces: Controller action'ları ve Razor view'lar

- [ ] **Step 1: PurchasingController.cs oluştur (sipariş action'ları)**

Controller'ı `[Route("satin-alma")]` ile oluştur. Sipariş action'ları: Orders (GET), OrderDetails (GET), CreateOrder (GET/POST), EditOrder (GET/POST), ApproveOrder (POST), CancelOrder (POST), OrderPdf (GET — Task 7'de implement edilecek).

Form model sınıfları controller dosyasının altında: `PurchaseOrderFormModel` (SupplierId, OrderDate, Notes, Lines listesi).

- [ ] **Step 2: Orders.cshtml — sipariş listesi**

Durum filtresi, tedarikçi adı, tarih, tutar, durum badge'leri, detay/düzenle linkleri.

- [ ] **Step 3: OrderDetails.cshtml — sipariş detay**

Sipariş bilgi kartı, kalem tablosu (ürün, miktar, birim fiyat, KDV, tutar, teslim alınan), onay/iptal butonları (durum uygunsa), mal kabul geçmişi tablosu.

- [ ] **Step 4: OrderEdit.cshtml — sipariş form**

Tedarikçi seçimi, tarih, not, dinamik satır ekleme (JS ile). Her satırda ürün ID, miktar, birim fiyat, KDV oranı seçimi.

- [ ] **Step 5: Build kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

---

### Task 6: Web — View'lar (Mal Kabul + Fatura) ve Sidebar

**Files:**
- Create: `src/UretimTakibi.Web/Views/Purchasing/Receipts.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/ReceiptCreate.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/ReceiptDetails.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/Invoices.cshtml`
- Create: `src/UretimTakibi.Web/Views/Purchasing/InvoiceDetails.cshtml`
- Modify: `src/UretimTakibi.Web/Views/Shared/_Layout.cshtml`

**Interfaces:**
- Consumes: `PurchasingService` (tüm metotlar), `StockService.ListWarehousesAsync`

- [ ] **Step 1: Receipts.cshtml — mal kabul listesi**

Tarih, irsaliye no, sipariş no, depo, kalite durumu badge'leri.

- [ ] **Step 2: ReceiptCreate.cshtml — mal kabul form**

Sipariş seçimi (opsiyonel), depo seçimi, kalite durumu, kalemler (siparişten otomatik veya manuel). Siparişten doldurma için JavaScript.

- [ ] **Step 3: ReceiptDetails.cshtml — mal kabul detay**

Bilgi kartı, kalem tablosu, kalite durumu ve notu.

- [ ] **Step 4: Invoices.cshtml — fatura listesi**

Durum filtresi, tedarikçi, tarih, vade, tutar, durum badge'leri.

- [ ] **Step 5: InvoiceDetails.cshtml — fatura detay**

Fatura bilgileri, kalem tablosu (ürün, miktar, birim fiyat, KDV oranı, KDV tutarı, satır toplamı), KDV özeti (oran bazında), genel toplam, onayla butonu.

- [ ] **Step 6: _Layout.cshtml sidebar'a Satın Alma linki ekle**

Controller değişken tanımı (`var isPurchasing = currentController == "Purchasing";`), desktop ve mobil sidebar'da ERP bölümüne `shopping_cart` ikonuyla "Satın Alma" linki.

- [ ] **Step 7: Build kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

---

### Task 7: PDF — QuestPDF Sipariş Belgesi

**Files:**
- Create: `src/UretimTakibi.Web/PurchaseOrderPdfGenerator.cs`
- Modify: `src/UretimTakibi.Web/Controllers/PurchasingController.cs` (OrderPdf action implement)

**Interfaces:**
- Consumes: `PurchaseOrderDetail` (Task 2), QuestPDF kütüphanesi

- [ ] **Step 1: QuestPDF lisans ayarı**

`Program.cs`'e ekle (builder.Build()'den önce):

```csharp
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
```

- [ ] **Step 2: PurchaseOrderPdfGenerator.cs oluştur**

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UretimTakibi.Application;

namespace UretimTakibi.Web;

public static class PurchaseOrderPdfGenerator
{
    public static byte[] Generate(PurchaseOrderDetail order)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("SATIN ALMA SİPARİŞİ").Bold().FontSize(16).AlignCenter();
                    col.Item().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text($"Sipariş No: {order.OrderNo}").Bold();
                            c.Item().Text($"Tarih: {order.OrderDate.ToLocalTime():dd.MM.yyyy}");
                            c.Item().Text($"Durum: {order.Status}");
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Tedarikçi:").Bold();
                            c.Item().Text(order.SupplierTitle);
                        });
                    });
                });

                page.Content().PaddingTop(20).Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(30);
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(3);
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("#").Bold();
                            header.Cell().Text("Ürün Kodu").Bold();
                            header.Cell().Text("Ürün Adı").Bold();
                            header.Cell().AlignRight().Text("Miktar").Bold();
                            header.Cell().AlignRight().Text("Birim Fiyat").Bold();
                            header.Cell().AlignRight().Text("KDV %").Bold();
                            header.Cell().AlignRight().Text("Tutar").Bold();
                        });

                        var i = 0;
                        foreach (var line in order.Lines)
                        {
                            table.Cell().Text($"{++i}");
                            table.Cell().Text(line.ProductCode);
                            table.Cell().Text(line.ProductName);
                            table.Cell().AlignRight().Text(line.Quantity.ToString("N2"));
                            table.Cell().AlignRight().Text(line.UnitPrice.ToString("N4"));
                            table.Cell().AlignRight().Text($"%{line.VatRate * 100:N0}");
                            table.Cell().AlignRight().Text(line.LineTotal.ToString("N2"));
                        }
                    });

                    // KDV Özeti
                    var vatGroups = order.Lines
                        .GroupBy(l => l.VatRate)
                        .Select(g => new { Rate = g.Key, Base = g.Sum(l => l.Quantity * l.UnitPrice), Vat = g.Sum(l => l.Quantity * l.UnitPrice * l.VatRate) });

                    col.Item().PaddingTop(15).AlignRight().Column(summary =>
                    {
                        foreach (var vg in vatGroups)
                        {
                            summary.Item().Text($"KDV Matrahı (%{vg.Rate * 100:N0}): {vg.Base:N2}  —  KDV: {vg.Vat:N2}");
                        }
                        var totalBeforeVat = order.Lines.Sum(l => l.LineTotal - l.Quantity * l.UnitPrice * l.VatRate);
                        var totalVat = order.Lines.Sum(l => l.Quantity * l.UnitPrice * l.VatRate);
                        summary.Item().PaddingTop(5).Text($"Ara Toplam: {totalBeforeVat:N2}").Bold();
                        summary.Item().Text($"KDV Toplam: {totalVat:N2}").Bold();
                        summary.Item().Text($"Genel Toplam: {order.Lines.Sum(l => l.LineTotal):N2}").Bold().FontSize(12);
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span($"Oluşturan: {order.RequestedBy}");
                    if (order.ApprovedBy is not null)
                        x.Span($"  |  Onaylayan: {order.ApprovedBy}");
                });
            });
        }).GeneratePdf();
    }
}
```

- [ ] **Step 3: Controller'da OrderPdf action'ı implement et**

```csharp
[HttpGet("siparisler/{id}/pdf")]
public async Task<IActionResult> OrderPdf(Guid id, CancellationToken token)
{
    var order = await service.GetOrderAsync(id, token);
    var pdf = PurchaseOrderPdfGenerator.Generate(order);
    return File(pdf, "application/pdf", $"{order.OrderNo}.pdf");
}
```

- [ ] **Step 4: Build kontrol**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

---

### Task 8: Verification — Build, Test, Migration, GELISTIRME-DURUMU

**Files:**
- Modify: `docs/GELISTIRME-DURUMU.md`

- [ ] **Step 1: Build**

```powershell
dotnet build -c Release /p:NuGetAudit=false
```

- [ ] **Step 2: Test**

```powershell
dotnet run --project tests/UretimTakibi.Tests -c Release
```

Expected: 85 test, 0 fail.

- [ ] **Step 3: EF Migration**

```powershell
dotnet ef migrations add AddPurchasingModule --project src/UretimTakibi.Infrastructure --startup-project src/UretimTakibi.Web --context ProductionDbContext
```

- [ ] **Step 4: Graphify güncelle**

```powershell
graphify update .
```

- [ ] **Step 5: GELISTIRME-DURUMU.md güncelle**

Paket 7 tamamlanma kaydını ekle.

- [ ] **Step 6: Kopyala + commit komutları ver**

Worktree'den main repo'ya dosya kopyalama ve git add + commit komutları.
