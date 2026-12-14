using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class MrpServiceTests
{
    private readonly InMemoryMrpRepository _repo = new();
    private readonly InMemoryStockRepository _stockRepo;
    private readonly MrpService _service;
    private readonly Guid _productId = Guid.CreateVersion7();
    private readonly Guid _componentId = Guid.CreateVersion7();
    private readonly Guid _warehouseId = Guid.CreateVersion7();
    private readonly Guid _lineId = Guid.CreateVersion7();

    public MrpServiceTests()
    {
        _stockRepo = new InMemoryStockRepository();
        var stockService = new StockService(_stockRepo, TimeProvider.System);

        // Seed products, warehouse and balance in stock repo
        _stockRepo.SeedProductWithId(_productId);
        _stockRepo.SeedProductWithId(_componentId);
        _stockRepo.SeedWarehouse(_warehouseId);
        _stockRepo.SeedBalance(_warehouseId, _componentId, 50m);

        _repo.SeedProduct(_productId, "FIN-001", "Mamul Ürün");
        _repo.SeedProduct(_componentId, "HAM-001", "Hammadde");
        _repo.SeedLine(_lineId, "HAT-1", "Pres Hattı 1");
        _repo.SeedBom(_productId, _componentId, 2.5m);
        _repo.SeedWarehouse(_warehouseId);

        _service = new MrpService(_repo, stockService, TimeProvider.System);
    }

    [Fact]
    public async Task MrpRun_produces_purchase_suggestion_when_stock_insufficient()
    {
        _repo.SeedSalesOrder(_productId, 100); // needs 250 component, have 50 → net 200
        var run = await _service.RunMrpAsync("test", TestContext.Current.CancellationToken);

        Assert.Equal(MrpRunStatus.Completed, run.Status);
        var purchaseSuggestion = run.Suggestions.FirstOrDefault(s => s.Type == MrpSuggestionType.Purchase);
        Assert.NotNull(purchaseSuggestion);
        Assert.Equal(200m, purchaseSuggestion.NetRequirement);
    }

    [Fact]
    public async Task MrpRun_produces_production_suggestion_for_finished_product()
    {
        _repo.SeedSalesOrder(_productId, 100);
        var run = await _service.RunMrpAsync("test", TestContext.Current.CancellationToken);

        var prodSuggestion = run.Suggestions.FirstOrDefault(s => s.Type == MrpSuggestionType.Production);
        Assert.NotNull(prodSuggestion);
        Assert.Equal(_productId, prodSuggestion.ProductId);
        Assert.Equal(100m, prodSuggestion.NetRequirement);
    }

    [Fact]
    public async Task MrpRun_no_suggestion_when_stock_sufficient()
    {
        _stockRepo.SeedBalance(_warehouseId, _componentId, 10000m);
        _stockRepo.SeedBalance(_warehouseId, _productId, 10000m);
        _repo.SeedSalesOrder(_productId, 10);
        var run = await _service.RunMrpAsync("test", TestContext.Current.CancellationToken);

        Assert.Empty(run.Suggestions);
    }

    [Fact]
    public async Task CreateProductionOrder_generates_bom_materials()
    {
        var order = await _service.CreateProductionOrderAsync(
            new SaveProductionOrder(_productId, null, 100,
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(5), null),
            "test", TestContext.Current.CancellationToken);

        Assert.StartsWith("PO-", order.OrderNo);
        Assert.Single(order.Materials);
        Assert.Equal(_componentId, order.Materials[0].ComponentId);
        Assert.Equal(250m, order.Materials[0].RequiredQuantity); // 100 × 2.5
    }

    [Fact]
    public async Task CreateProductionOrder_rejects_zero_quantity()
    {
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateProductionOrderAsync(
                new SaveProductionOrder(_productId, null, 0,
                    DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), null),
                "test", TestContext.Current.CancellationToken));
        Assert.Equal(ProductionError.InvalidInput, ex.Error);
    }

    [Fact]
    public async Task ProductionOrder_lifecycle_planned_to_completed()
    {
        var order = await _service.CreateProductionOrderAsync(
            new SaveProductionOrder(_productId, null, 50,
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(3), null),
            "test", TestContext.Current.CancellationToken);

        Assert.Equal(ProductionOrderStatus.Planned, order.Status);

        await _service.ReleaseProductionOrderAsync(order.Id, "test", TestContext.Current.CancellationToken);
        var released = await _service.GetProductionOrderAsync(order.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ProductionOrderStatus.Released, released!.Status);

        await _service.StartProductionOrderAsync(order.Id, TestContext.Current.CancellationToken);
        var started = await _service.GetProductionOrderAsync(order.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ProductionOrderStatus.InProgress, started!.Status);
        Assert.NotNull(started.ActualStart);

        // Seed enough stock for material consumption
        _stockRepo.SeedBalance(_warehouseId, _componentId, 200m);

        await _service.CompleteProductionOrderAsync(order.Id, 50, _warehouseId, "test", TestContext.Current.CancellationToken);
        var completed = await _service.GetProductionOrderAsync(order.Id, TestContext.Current.CancellationToken);
        Assert.Equal(ProductionOrderStatus.Completed, completed!.Status);
        Assert.Equal(50m, completed.CompletedQuantity);
    }

    [Fact]
    public async Task Cancel_completed_order_throws()
    {
        var order = await _service.CreateProductionOrderAsync(
            new SaveProductionOrder(_productId, null, 10,
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1), null),
            "test", TestContext.Current.CancellationToken);
        await _service.ReleaseProductionOrderAsync(order.Id, "test", TestContext.Current.CancellationToken);
        await _service.StartProductionOrderAsync(order.Id, TestContext.Current.CancellationToken);
        _stockRepo.SeedBalance(_warehouseId, _componentId, 100m);
        await _service.CompleteProductionOrderAsync(order.Id, 10, _warehouseId, "test", TestContext.Current.CancellationToken);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CancelProductionOrderAsync(order.Id, TestContext.Current.CancellationToken));
        Assert.Equal(ProductionError.Conflict, ex.Error);
    }

    [Fact]
    public async Task Capacity_initialize_creates_slots()
    {
        var from = new DateOnly(2026, 12, 15);
        var to = new DateOnly(2026, 12, 19);
        await _service.InitializeCapacityAsync(_lineId, from, to, 8m, "test", TestContext.Current.CancellationToken);

        var slots = await _service.ListCapacityAsync(_lineId, from, to, TestContext.Current.CancellationToken);
        Assert.Equal(5, slots.Count);
        Assert.All(slots, s => Assert.Equal(8m, s.AvailableHours));
    }
}

// In-memory repository
internal sealed class InMemoryMrpRepository : IMrpRepository
{
    private readonly List<MrpRun> _runs = [];
    private readonly List<ProductionOrder> _orders = [];
    private readonly List<CapacitySlot> _slots = [];
    private readonly Dictionary<Guid, Product> _products = new();
    private readonly Dictionary<Guid, BomHeader> _boms = new();
    private readonly List<SalesOrder> _salesOrders = [];
    private readonly Dictionary<Guid, ProductionLine> _lines = new();
    private readonly Dictionary<Guid, Warehouse> _warehouses = new();
    private int _orderSeq;

    public void SeedProduct(Guid id, string code, string name)
        => _products[id] = new Product { Id = id, Code = code, Name = name };

    public void SeedLine(Guid id, string code, string name)
        => _lines[id] = new ProductionLine { Id = id, Code = code, Name = name };

    public void SeedWarehouse(Guid id)
        => _warehouses[id] = new Warehouse { Id = id, Code = "DP-01", Name = "Ana Depo", CreatedAt = DateTimeOffset.UtcNow };

    public void SeedBom(Guid productId, Guid componentId, decimal qty)
    {
        var bom = new BomHeader
        {
            Id = Guid.CreateVersion7(),
            ProductId = productId,
            Version = 1,
            ValidFrom = DateTimeOffset.UtcNow.AddDays(-1),
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = "seed",
            Lines = [new BomLine { Id = Guid.CreateVersion7(), ComponentId = componentId, Quantity = qty, SortOrder = 1 }]
        };
        _boms[productId] = bom;

        // Set navigation
        if (_products.TryGetValue(productId, out var p))
            typeof(BomHeader).GetProperty("Product")!.SetValue(bom, p);
        if (_products.TryGetValue(componentId, out var c))
            typeof(BomLine).GetProperty("Component")!.SetValue(bom.Lines[0], c);
    }

    public void SeedSalesOrder(Guid productId, decimal qty)
    {
        var order = new SalesOrder
        {
            Id = Guid.CreateVersion7(),
            OrderNo = $"SO-TEST-{_salesOrders.Count + 1:D4}",
            CustomerId = Guid.CreateVersion7(),
            OrderDate = DateTimeOffset.UtcNow,
            RequestedDeliveryDate = DateTimeOffset.UtcNow.AddDays(14),
            Status = SalesOrderStatus.Confirmed,
            CreatedBy = "seed",
            CreatedAt = DateTimeOffset.UtcNow,
            Lines = [new SalesOrderLine
            {
                Id = Guid.CreateVersion7(),
                ProductId = productId,
                Quantity = qty,
                UnitPrice = 100m,
                VatRate = 0.20m,
                SortOrder = 1
            }]
        };

        if (_products.TryGetValue(productId, out var p))
            typeof(SalesOrderLine).GetProperty("Product")!.SetValue(order.Lines[0], p);

        _salesOrders.Add(order);
    }

    public Task<MrpRun?> GetRunAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_runs.FirstOrDefault(r => r.Id == id));

    public Task<IReadOnlyList<MrpRun>> ListRunsAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<MrpRun>>(_runs);

    public Task AddRunAsync(MrpRun run, CancellationToken token) { _runs.Add(run); return Task.CompletedTask; }

    public Task<ProductionOrder?> GetProductionOrderAsync(Guid id, CancellationToken token)
    {
        var o = _orders.FirstOrDefault(o => o.Id == id);
        return Task.FromResult(o);
    }

    public Task<IReadOnlyList<ProductionOrder>> ListProductionOrdersAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<ProductionOrder>>(_orders);

    public Task AddProductionOrderAsync(ProductionOrder order, CancellationToken token)
    {
        if (_products.TryGetValue(order.ProductId, out var p))
            typeof(ProductionOrder).GetProperty("Product")!.SetValue(order, p);
        foreach (var m in order.Materials)
            if (_products.TryGetValue(m.ComponentId, out var c))
                typeof(ProductionOrderMaterial).GetProperty("Component")!.SetValue(m, c);
        _orders.Add(order);
        return Task.CompletedTask;
    }

    public Task<int> GetNextProductionOrderSeqAsync(DateTimeOffset date, CancellationToken token) =>
        Task.FromResult(++_orderSeq);

    public Task<IReadOnlyList<CapacitySlot>> ListCapacitySlotsAsync(Guid? lineId, DateOnly from, DateOnly to, CancellationToken token) =>
        Task.FromResult<IReadOnlyList<CapacitySlot>>(
            _slots.Where(s => (!lineId.HasValue || s.LineId == lineId) && s.SlotDate >= from && s.SlotDate <= to).ToList());

    public Task<CapacitySlot?> GetCapacitySlotAsync(Guid lineId, DateOnly date, CancellationToken token) =>
        Task.FromResult(_slots.FirstOrDefault(s => s.LineId == lineId && s.SlotDate == date));

    public Task AddCapacitySlotAsync(CapacitySlot slot, CancellationToken token)
    {
        if (_lines.TryGetValue(slot.LineId, out var line))
            typeof(CapacitySlot).GetProperty("Line")!.SetValue(slot, line);
        _slots.Add(slot);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<SalesOrder>> GetConfirmedSalesOrdersAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<SalesOrder>>(_salesOrders.Where(o => o.Status == SalesOrderStatus.Confirmed).ToList());

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, DateTimeOffset asOf, CancellationToken token) =>
        Task.FromResult(_boms.TryGetValue(productId, out var bom) && bom.ValidFrom <= asOf && (bom.ValidTo == null || bom.ValidTo > asOf)
            ? bom : null);

    public Task<IReadOnlyList<ProductionLine>> ListLinesAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<ProductionLine>>(_lines.Values.ToList());

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
