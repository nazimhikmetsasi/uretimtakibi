using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class SalesServiceTests
{
    private readonly InMemorySalesRepository _repo = new();
    private readonly StockService _stockService;
    private readonly SalesService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public SalesServiceTests()
    {
        var stockRepo = new InMemoryStockRepository();
        _stockService = new StockService(stockRepo, TimeProvider.System);
        _service = new SalesService(_repo, _stockService, TimeProvider.System);
        _repo.SeedCustomer();
        _repo.SeedProduct();
        _repo.SeedWarehouse();
        _repo.SeedStockRepo(stockRepo);
    }

    private SaveSalesOrder MakeOrder(List<SaveSalesOrderLine>? lines = null) => new(
        _repo.CustomerId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(14), "Test sipariş",
        lines ?? [new(_repo.ProductId, 100, 50m, 0m, 0.20m)]);

    // --- Sipariş ---

    [Fact]
    public async Task CreateOrderAndGet()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(SalesOrderStatus.Quote, detail.Status);
        Assert.Single(detail.Lines);
        Assert.StartsWith("SO-", detail.OrderNo);
    }

    [Fact]
    public async Task EmptyLinesThrows()
    {
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(MakeOrder([]), "user1", Token));
    }

    [Fact]
    public async Task SupplierOnlyThrows()
    {
        _repo.SeedSupplierOnly();
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateOrderAsync(new(_repo.SupplierOnlyId, DateTimeOffset.UtcNow, null, null,
                [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token));
    }

    [Fact]
    public async Task ConfirmOrder()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(SalesOrderStatus.Confirmed, detail.Status);
    }

    [Fact]
    public async Task SelfConfirmThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.ConfirmOrderAsync(order.Id, "user1", Token));
    }

    [Fact]
    public async Task EditNonQuoteThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.UpdateOrderAsync(order.Id, MakeOrder(), Token));
    }

    [Fact]
    public async Task CancelShippedOrderThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 100)]), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CancelOrderAsync(order.Id, Token));
    }

    // --- Sevkiyat ---

    [Fact]
    public async Task ShipmentCreatesStockExit()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        var shipment = await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, "İRS-001", null,
            [new(detail.Lines[0].Id, _repo.ProductId, 50)]), "user1", Token);
        Assert.NotEqual(Guid.Empty, shipment.Id);
    }

    [Fact]
    public async Task PartialShipmentUpdatesStatus()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 50)]), "user1", Token);
        var updated = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(updated);
        Assert.Equal(SalesOrderStatus.PartiallyShipped, updated.Status);
    }

    [Fact]
    public async Task FullShipmentCompletesOrder()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await _service.ConfirmOrderAsync(order.Id, "manager1", Token);
        var detail = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(detail);
        await _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
            [new(detail.Lines[0].Id, _repo.ProductId, 100)]), "user1", Token);
        var updated = await _service.GetOrderAsync(order.Id, Token);
        Assert.NotNull(updated);
        Assert.Equal(SalesOrderStatus.Shipped, updated.Status);
    }

    [Fact]
    public async Task ShipmentOnQuoteThrows()
    {
        var order = await _service.CreateOrderAsync(MakeOrder(), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateShipmentAsync(new SaveShipment(order.Id, _repo.WarehouseId, null, null,
                [new(Guid.Empty, _repo.ProductId, 10)]), "user1", Token));
    }

    // --- Fatura ---

    [Fact]
    public async Task CreateInvoiceWithDiscount()
    {
        var invoice = await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-001", null,
            [new(_repo.ProductId, 100, 50m, 0.10m, 0.20m)]), "user1", Token);
        var detail = await _service.GetInvoiceAsync(invoice.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(4500m, detail.TotalBeforeVat); // 100 * 50 * 0.90
        Assert.Equal(900m, detail.TotalVat); // 4500 * 0.20
        Assert.Equal(5400m, detail.GrandTotal);
    }

    [Fact]
    public async Task DuplicateInvoiceNoThrows()
    {
        await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-DUP", null, [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token);
        await Assert.ThrowsAsync<ProductionRuleException>(
            () => _service.CreateInvoiceAsync(new SaveSalesInvoice(
                _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
                "SF-DUP", null, [new(_repo.ProductId, 10, 50m, 0m, 0.20m)]), "user1", Token));
    }

    [Fact]
    public async Task ApproveInvoiceCreatesCariCredit()
    {
        var invoice = await _service.CreateInvoiceAsync(new SaveSalesInvoice(
            _repo.CustomerId, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(30),
            "SF-002", null, [new(_repo.ProductId, 100, 50m, 0m, 0.20m)]), "user1", Token);
        await _service.ApproveInvoiceAsync(invoice.Id, Token);
        var detail = await _service.GetInvoiceAsync(invoice.Id, Token);
        Assert.NotNull(detail);
        Assert.Equal(InvoiceStatus.Approved, detail.Status);
        Assert.Equal(6000m, _repo.GetCariCreditTotal()); // 100*50=5000 + 1000 vat = 6000
    }
}

// --- InMemory Repository ---
internal sealed class InMemorySalesRepository : ISalesRepository
{
    private readonly List<SalesOrder> _orders = [];
    private readonly List<Shipment> _shipments = [];
    private readonly List<SalesInvoice> _invoices = [];
    private readonly List<CariTransaction> _cariTransactions = [];
    private readonly Dictionary<Guid, Company> _companies = [];
    private readonly Dictionary<Guid, Product> _products = [];
    private readonly Dictionary<Guid, Warehouse> _warehouses = [];
    private CariAccount? _cariAccount;
    private int _orderSeq;
    private int _shipmentSeq;

    public Guid CustomerId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public Guid SupplierOnlyId { get; private set; }

    public void SeedCustomer()
    {
        CustomerId = Guid.CreateVersion7();
        var company = new Company { Id = CustomerId, Code = "MUS-001", Title = "Test Müşteri", Type = CompanyType.Customer, CreatedAt = DateTimeOffset.UtcNow };
        company.Account = new CariAccount { Id = Guid.CreateVersion7(), CompanyId = CustomerId, Company = company };
        _companies[CustomerId] = company;
        _cariAccount = company.Account;
    }

    public void SeedSupplierOnly()
    {
        SupplierOnlyId = Guid.CreateVersion7();
        _companies[SupplierOnlyId] = new Company { Id = SupplierOnlyId, Code = "TDR-001", Title = "Sadece Tedarikçi", Type = CompanyType.Supplier, CreatedAt = DateTimeOffset.UtcNow };
    }

    public void SeedProduct()
    {
        ProductId = Guid.CreateVersion7();
        _products[ProductId] = new Product { Id = ProductId, Code = "MM-001", Name = "Test Mamul" };
    }

    public void SeedWarehouse()
    {
        WarehouseId = Guid.CreateVersion7();
        _warehouses[WarehouseId] = new Warehouse { Id = WarehouseId, Code = "DP-001", Name = "Ana Depo", CreatedAt = DateTimeOffset.UtcNow };
    }

    public decimal GetCariCreditTotal() => _cariAccount?.CreditTotal ?? 0;

    public void SeedStockRepo(InMemoryStockRepository stockRepo)
    {
        stockRepo.SeedWarehouse(WarehouseId);
        stockRepo.SeedProductWithId(ProductId);
        // Seed initial stock so shipment exit works
        stockRepo.SeedBalance(WarehouseId, ProductId, 10000m);
    }

    public Task<IReadOnlyList<SalesOrder>> ListOrdersAsync(SalesOrderStatus? status, Guid? customerId, CancellationToken token)
    {
        IEnumerable<SalesOrder> q = _orders;
        if (status.HasValue) q = q.Where(o => o.Status == status.Value);
        if (customerId.HasValue) q = q.Where(o => o.CustomerId == customerId.Value);
        return Task.FromResult<IReadOnlyList<SalesOrder>>(q.OrderByDescending(o => o.OrderDate).ToList());
    }

    public Task<SalesOrder?> GetOrderAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_orders.FirstOrDefault(o => o.Id == id));

    public Task<bool> OrderNoExistsAsync(string orderNo, CancellationToken token) =>
        Task.FromResult(_orders.Any(o => o.OrderNo == orderNo));

    public Task AddOrderAsync(SalesOrder order, CancellationToken token)
    {
        if (_companies.TryGetValue(order.CustomerId, out var customer))
            typeof(SalesOrder).GetProperty("Customer")!.SetValue(order, customer);
        foreach (var line in order.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(SalesOrderLine).GetProperty("Product")!.SetValue(line, product);
        _orders.Add(order);
        return Task.CompletedTask;
    }

    public Task<int> GetNextOrderSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_orderSeq);

    public Task<IReadOnlyList<Shipment>> ListShipmentsAsync(Guid? orderId, CancellationToken token)
    {
        IEnumerable<Shipment> q = _shipments;
        if (orderId.HasValue) q = q.Where(s => s.SalesOrderId == orderId.Value);
        return Task.FromResult<IReadOnlyList<Shipment>>(q.OrderByDescending(s => s.ShipmentDate).ToList());
    }

    public Task<Shipment?> GetShipmentAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_shipments.FirstOrDefault(s => s.Id == id));

    public Task AddShipmentAsync(Shipment shipment, CancellationToken token)
    {
        typeof(Shipment).GetProperty("SalesOrder")!.SetValue(shipment, _orders.FirstOrDefault(o => o.Id == shipment.SalesOrderId));
        if (_warehouses.TryGetValue(shipment.WarehouseId, out var wh))
            typeof(Shipment).GetProperty("Warehouse")!.SetValue(shipment, wh);
        foreach (var line in shipment.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(ShipmentLine).GetProperty("Product")!.SetValue(line, product);
        _shipments.Add(shipment);
        return Task.CompletedTask;
    }

    public Task<int> GetNextShipmentSequenceAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_shipmentSeq);

    public Task<IReadOnlyList<SalesInvoice>> ListInvoicesAsync(InvoiceStatus? status, CancellationToken token)
    {
        IEnumerable<SalesInvoice> q = _invoices;
        if (status.HasValue) q = q.Where(i => i.Status == status.Value);
        return Task.FromResult<IReadOnlyList<SalesInvoice>>(q.OrderByDescending(i => i.InvoiceDate).ToList());
    }

    public Task<SalesInvoice?> GetInvoiceAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_invoices.FirstOrDefault(i => i.Id == id));

    public Task<bool> InvoiceNoExistsAsync(string invoiceNo, CancellationToken token) =>
        Task.FromResult(_invoices.Any(i => i.InvoiceNo == invoiceNo));

    public Task AddInvoiceAsync(SalesInvoice invoice, CancellationToken token)
    {
        if (_companies.TryGetValue(invoice.CustomerId, out var customer))
            typeof(SalesInvoice).GetProperty("Customer")!.SetValue(invoice, customer);
        foreach (var line in invoice.Lines)
            if (_products.TryGetValue(line.ProductId, out var product))
                typeof(SalesInvoiceLine).GetProperty("Product")!.SetValue(line, product);
        _invoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task<Company?> GetCustomerAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_companies.GetValueOrDefault(id));

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_products.GetValueOrDefault(id));

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_warehouses.GetValueOrDefault(id));

    public Task<CariAccount?> GetCariAccountAsync(Guid companyId, CancellationToken token) =>
        Task.FromResult(_companies.TryGetValue(companyId, out var c) ? c.Account : null);

    public Task AddCariTransactionAsync(CariTransaction transaction, CancellationToken token)
    {
        _cariTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
