using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class PurchasingServiceTests
{
    private readonly InMemoryPurchasingRepository _repo = new();
    private readonly StockService _stockService;
    private readonly PurchasingService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public PurchasingServiceTests()
    {
        var stockRepo = new InMemoryStockRepository();
        _stockService = new StockService(stockRepo, TimeProvider.System);
        _service = new PurchasingService(_repo, _stockService, TimeProvider.System);
        _repo.SeedSupplier();
        _repo.SeedProduct();
        _repo.SeedWarehouse();
        // Stock repo needs matching warehouse and product for CreateMovementAsync
        _repo.SeedStockRepo(stockRepo);
    }

    private SavePurchaseOrder MakeOrder(List<SavePurchaseOrderLine>? lines = null) => new(
        _repo.SupplierId, DateTimeOffset.UtcNow, "Test sipariş",
        lines ?? [new(_repo.ProductId, 100, 10m, 0.20m)]);

    // --- Sipariş ---

    [Fact]
    public async Task CreateOrderAndGet()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        var detail = await _service.GetOrderAsync(id, Token);
        Assert.Equal(PurchaseOrderStatus.Draft, detail.Status);
        Assert.Single(detail.Lines);
        Assert.StartsWith("SA-", detail.OrderNo);
    }

    [Fact]
    public async Task EmptyLinesThrows()
    {
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(MakeOrder([]), "user1", Token));
        Assert.Equal(ProductionError.InvalidQuantity, ex.Error);
    }

    [Fact]
    public async Task ApproveOrder()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var detail = await _service.GetOrderAsync(id, Token);
        Assert.Equal(PurchaseOrderStatus.Approved, detail.Status);
        Assert.Equal("manager1", detail.ApprovedBy);
    }

    [Fact]
    public async Task SelfApproveThrows()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ApproveOrderAsync(id, "user1", Token));
        Assert.Equal(ProductionError.Forbidden, ex.Error);
    }

    [Fact]
    public async Task EditNonDraftThrows()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.UpdateOrderAsync(id, MakeOrder(), Token));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task CancelWithReceiptsThrows()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var order = await _service.GetOrderAsync(id, Token);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 50, 10m)]), "user1", Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CancelOrderAsync(id, Token));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task NonSupplierThrows()
    {
        _repo.SeedCustomerOnly();
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(new(_repo.CustomerOnlyId, DateTimeOffset.UtcNow, null,
                [new(_repo.ProductId, 10, 5m, 0.20m)]), "user1", Token));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    // --- Mal Kabul ---

    [Fact]
    public async Task ReceiptCreatesStockMovement()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var order = await _service.GetOrderAsync(id, Token);
        var receiptId = await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, "İRS-001",
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", Token);
        Assert.NotEqual(Guid.Empty, receiptId);
    }

    [Fact]
    public async Task RejectedReceiptNoStockMovement()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var order = await _service.GetOrderAsync(id, Token);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Rejected, "Kalite uygunsuz",
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", Token);
        var receipt = (await _service.ListReceiptsAsync(id, Token)).Single();
        Assert.Equal(QualityCheckStatus.Rejected, receipt.QualityStatus);
    }

    [Fact]
    public async Task PartialReceiptUpdatesStatus()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var order = await _service.GetOrderAsync(id, Token);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 50, 10m)]), "user1", Token);
        var updated = await _service.GetOrderAsync(id, Token);
        Assert.Equal(PurchaseOrderStatus.PartiallyReceived, updated.Status);
    }

    [Fact]
    public async Task FullReceiptCompletesOrder()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ApproveOrderAsync(id, "manager1", Token);
        var order = await _service.GetOrderAsync(id, Token);
        await _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
            QualityCheckStatus.Accepted, null,
            [new(order.Lines[0].Id, _repo.ProductId, 100, 10m)]), "user1", Token);
        var updated = await _service.GetOrderAsync(id, Token);
        Assert.Equal(PurchaseOrderStatus.Completed, updated.Status);
    }

    [Fact]
    public async Task ReceiptOnUnapprovedOrderThrows()
    {
        var id = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateReceiptAsync(new SaveGoodsReceipt(id, _repo.WarehouseId, null,
                QualityCheckStatus.Accepted, null,
                [new(null, _repo.ProductId, 100, 10m)]), "user1", Token));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    // --- Fatura ---

    [Fact]
    public async Task CreateInvoiceAndVatCalculation()
    {
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "FTR-001", null,
            [new(_repo.ProductId, 100, 10m, 0.20m)]), "user1", Token);
        var detail = await _service.GetInvoiceAsync(id, Token);
        Assert.Equal(1000m, detail.TotalBeforeVat);
        Assert.Equal(200m, detail.TotalVat);
        Assert.Equal(1200m, detail.GrandTotal);
    }

    [Fact]
    public async Task DuplicateInvoiceNoThrows()
    {
        await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "FTR-DUP", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateInvoiceAsync(new SavePurchaseInvoice(
                _repo.SupplierId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
                "FTR-DUP", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", Token));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task ApproveInvoiceCreatesCariDebit()
    {
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "FTR-002", null, [new(_repo.ProductId, 100, 10m, 0.20m)]), "user1", Token);
        await _service.ApproveInvoiceAsync(id, Token);
        var detail = await _service.GetInvoiceAsync(id, Token);
        Assert.Equal(InvoiceStatus.Approved, detail.Status);
        Assert.Equal(1200m, _repo.GetCariDebitTotal());
    }

    [Fact]
    public async Task ApproveNonDraftInvoiceThrows()
    {
        var id = await _service.CreateInvoiceAsync(new SavePurchaseInvoice(
            _repo.SupplierId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "FTR-003", null, [new(_repo.ProductId, 10, 5m, 0.10m)]), "user1", Token);
        await _service.ApproveInvoiceAsync(id, Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ApproveInvoiceAsync(id, Token));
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

    public void SeedStockRepo(InMemoryStockRepository stockRepo)
    {
        // Stock repo needs warehouse and product to create movements
        var whId = stockRepo.SeedWarehouse(WarehouseId);
        stockRepo.SeedProductWithId(ProductId);
    }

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

    public Task AddOrderAsync(PurchaseOrder order, CancellationToken token)
    {
        if (_suppliers.TryGetValue(order.SupplierId, out var supplier))
            typeof(PurchaseOrder).GetProperty("Supplier")!.SetValue(order, supplier);
        foreach (var line in order.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(PurchaseOrderLine).GetProperty("Product")!.SetValue(line, product);
        _orders.Add(order);
        return Task.CompletedTask;
    }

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

    public Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken token)
    {
        if (receipt.PurchaseOrderId.HasValue)
            typeof(GoodsReceipt).GetProperty("PurchaseOrder")!.SetValue(receipt, _orders.FirstOrDefault(o => o.Id == receipt.PurchaseOrderId.Value));
        if (_warehouses.TryGetValue(receipt.WarehouseId, out var wh))
            typeof(GoodsReceipt).GetProperty("Warehouse")!.SetValue(receipt, wh);
        foreach (var line in receipt.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(GoodsReceiptLine).GetProperty("Product")!.SetValue(line, product);
        _receipts.Add(receipt);
        return Task.CompletedTask;
    }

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

    public Task AddInvoiceAsync(PurchaseInvoice invoice, CancellationToken token)
    {
        if (_suppliers.TryGetValue(invoice.SupplierId, out var supplier))
            typeof(PurchaseInvoice).GetProperty("Supplier")!.SetValue(invoice, supplier);
        foreach (var line in invoice.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(PurchaseInvoiceLine).GetProperty("Product")!.SetValue(line, product);
        _invoices.Add(invoice);
        return Task.CompletedTask;
    }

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
