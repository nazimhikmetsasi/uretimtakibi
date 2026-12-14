using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class StockServiceTests
{
    private readonly InMemoryStockRepository _repo = new();
    private readonly StockService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public StockServiceTests() => _service = new StockService(_repo, TimeProvider.System);

    [Fact]
    public async Task CreateWarehouseAndGet()
    {
        var id = await _service.CreateWarehouseAsync(new SaveWarehouse("WH-01", "Ana Depo", "Bina A", "Ali Yılmaz"), Token);
        var detail = await _service.GetWarehouseAsync(id, Token);

        Assert.NotNull(detail);
        Assert.Equal("WH-01", detail.Code);
        Assert.Equal("Ana Depo", detail.Name);
        Assert.True(detail.IsActive);
    }

    [Fact]
    public async Task DuplicateWarehouseCodeThrows()
    {
        await _service.CreateWarehouseAsync(new SaveWarehouse("DUP", "Depo 1", null, null), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateWarehouseAsync(new SaveWarehouse("DUP", "Depo 2", null, null), Token));
        Assert.Contains("DUP", ex.Message);
    }

    [Fact]
    public async Task EmptyWarehouseCodeThrows()
    {
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateWarehouseAsync(new SaveWarehouse("", "Depo", null, null), Token));
        Assert.Contains("boş", ex.Message);
    }

    [Fact]
    public async Task UpdateWarehouse()
    {
        var id = await _service.CreateWarehouseAsync(new SaveWarehouse("UPD", "Eski", null, null), Token);
        await _service.UpdateWarehouseAsync(id, new SaveWarehouse("UPD", "Yeni", "Bina B", "Veli"), Token);
        var detail = await _service.GetWarehouseAsync(id, Token);

        Assert.Equal("Yeni", detail!.Name);
        Assert.Equal("Bina B", detail.Location);
    }

    [Fact]
    public async Task InboundMovementCreatesBalance()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("IN-WH", "Giriş Depo", null, null), Token);
        var productId = _repo.SeedProduct("MAT-01", "Hammadde 1", 50m);

        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 100, 10m, "FAT-001", null, null, null), "test", Token);

        var balances = await _service.GetBalancesAsync(whId, productId, token: Token);
        Assert.Single(balances);
        Assert.Equal(100m, balances[0].Quantity);
        Assert.Equal(10m, balances[0].UnitCost);
        Assert.Equal(1000m, balances[0].TotalValue);
    }

    [Fact]
    public async Task SecondInboundCalculatesWeightedAverage()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("AVG-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("AVG-01", "Ortalama Test", null);

        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 100, 10m, null, null, null, null), "test", Token);
        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 200, 20m, null, null, null, null), "test", Token);

        var balances = await _service.GetBalancesAsync(whId, productId, token: Token);
        Assert.Equal(300m, balances[0].Quantity);
        // (100*10 + 200*20) / 300 = 5000/300 = 16.6667
        Assert.Equal(16.6667m, Math.Round(balances[0].UnitCost, 4));
    }

    [Fact]
    public async Task OutboundReducesBalance()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("OUT-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("OUT-01", "Çıkış Test", null);

        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 100, 10m, null, null, null, null), "test", Token);
        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.SaleOut, 30, 10m, null, null, null, null), "test", Token);

        var balances = await _service.GetBalancesAsync(whId, productId, token: Token);
        Assert.Equal(70m, balances[0].Quantity);
    }

    [Fact]
    public async Task InsufficientBalanceThrows()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("LOW-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("LOW-01", "Yetersiz", null);

        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 10, 5m, null, null, null, null), "test", Token);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateMovementAsync(new SaveStockMovement(
                whId, productId, StockMovementType.SaleOut, 20, 5m, null, null, null, null), "test", Token));
        Assert.Contains("Yetersiz", ex.Message);
    }

    [Fact]
    public async Task TransferCreatesDoubleEntry()
    {
        var srcId = await _service.CreateWarehouseAsync(new SaveWarehouse("SRC", "Kaynak", null, null), Token);
        var dstId = await _service.CreateWarehouseAsync(new SaveWarehouse("DST", "Hedef", null, null), Token);
        var productId = _repo.SeedProduct("TRN-01", "Transfer Ürün", null);

        await _service.CreateMovementAsync(new SaveStockMovement(
            srcId, productId, StockMovementType.PurchaseIn, 50, 8m, null, null, null, null), "test", Token);

        var groupId = await _service.CreateTransferAsync(new SaveTransfer(
            srcId, dstId, productId, 20, "TRN-001", null), "test", Token);

        var movements = await _service.ListMovementsAsync(token: Token);
        var transferMoves = movements.Where(m => m.TransferGroupId == groupId).ToList();
        Assert.Equal(2, transferMoves.Count);
        Assert.Contains(transferMoves, m => m.Type == StockMovementType.TransferOut);
        Assert.Contains(transferMoves, m => m.Type == StockMovementType.TransferIn);

        var srcBalance = await _service.GetBalancesAsync(srcId, productId, token: Token);
        var dstBalance = await _service.GetBalancesAsync(dstId, productId, token: Token);
        Assert.Equal(30m, srcBalance[0].Quantity);
        Assert.Equal(20m, dstBalance[0].Quantity);
    }

    [Fact]
    public async Task TransferSameWarehouseThrows()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("SAME", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("SAME-01", "Aynı Depo", null);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateTransferAsync(new SaveTransfer(whId, whId, productId, 10, null, null), "test", Token));
        Assert.Contains("aynı", ex.Message);
    }

    [Fact]
    public async Task PendingApproveCreatesMovement()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("PND-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("PND-01", "Pending Mamul", 100m);
        var componentId = _repo.SeedProduct("PND-02", "Pending Hammadde", 20m);

        // Seed component stock
        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, componentId, StockMovementType.PurchaseIn, 500, 20m, null, null, null, null), "test", Token);

        // Seed BOM
        _repo.SeedBom(productId, componentId, 2.5m);

        var prodId = Guid.CreateVersion7();
        await _service.CreatePendingFromProductionAsync(prodId, whId, productId, Token);

        var pending = await _service.ListPendingAsync(PendingMovementStatus.Pending, Token);
        Assert.Equal(2, pending.Count);

        foreach (var p in pending)
            await _service.ApprovePendingAsync(p.Id, "depocu", null, Token);

        var approved = await _service.ListPendingAsync(PendingMovementStatus.Approved, Token);
        Assert.Equal(2, approved.Count);

        var balances = await _service.GetBalancesAsync(whId, token: Token);
        var mamulBalance = balances.First(b => b.ProductId == productId);
        Assert.Equal(1m, mamulBalance.Quantity);
    }

    [Fact]
    public async Task PendingReject()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("REJ-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("REJ-01", "Reject Test", 50m);

        await _service.CreatePendingFromProductionAsync(Guid.CreateVersion7(), whId, productId, Token);

        var pending = await _service.ListPendingAsync(PendingMovementStatus.Pending, Token);
        await _service.RejectPendingAsync(pending[0].Id, "depocu", "Hatalı bildirim", Token);

        var rejected = await _service.ListPendingAsync(PendingMovementStatus.Rejected, Token);
        Assert.Single(rejected);
    }

    [Fact]
    public async Task BelowMinStockQuery()
    {
        var whId = await _service.CreateWarehouseAsync(new SaveWarehouse("MIN-WH", "Depo", null, null), Token);
        var productId = _repo.SeedProduct("MIN-01", "Min Stok", null, minStock: 100);

        await _service.CreateMovementAsync(new SaveStockMovement(
            whId, productId, StockMovementType.PurchaseIn, 50, 5m, null, null, null, null), "test", Token);

        var belowMin = await _service.GetBalancesAsync(belowMinOnly: true, token: Token);
        Assert.Single(belowMin);
        Assert.True(belowMin[0].IsBelowMin);
    }
}

internal sealed class InMemoryStockRepository : IStockRepository
{
    private readonly List<Warehouse> _warehouses = [];
    private readonly List<StockMovement> _movements = [];
    private readonly List<StockBalance> _balances = [];
    private readonly List<PendingStockMovement> _pending = [];
    private readonly List<Product> _products = [];
    private readonly List<BomHeader> _boms = [];

    public Guid SeedWarehouse(Guid id)
    {
        var w = new Warehouse { Id = id, Code = "WH-SEED", Name = "Seed Depo", CreatedAt = DateTimeOffset.UtcNow };
        _warehouses.Add(w);
        return id;
    }

    public void SeedProductWithId(Guid id)
    {
        _products.Add(new Product { Id = id, Code = "P-SEED", Name = "Seed Ürün", IdealCycleSeconds = 0 });
    }

    public Guid SeedProduct(string code, string name, decimal? unitCost, decimal? minStock = null)
    {
        var p = new Product
        {
            Id = Guid.CreateVersion7(),
            Code = code,
            Name = name,
            IdealCycleSeconds = 0,
            UnitCost = unitCost,
            MinStockLevel = minStock
        };
        _products.Add(p);
        return p.Id;
    }

    public void SeedBom(Guid productId, Guid componentId, decimal quantity)
    {
        var component = _products.First(p => p.Id == componentId);
        var bomId = Guid.CreateVersion7();
        _boms.Add(new BomHeader
        {
            Id = bomId,
            ProductId = productId,
            Version = 1,
            ValidFrom = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedBy = "test",
            Lines = [new BomLine { Id = Guid.CreateVersion7(), BomHeaderId = bomId, ComponentId = componentId, Component = component, Quantity = quantity, SortOrder = 1 }]
        });
    }

    public Task<IReadOnlyList<Warehouse>> ListWarehousesAsync(string? search, bool activeOnly, CancellationToken token)
    {
        var query = _warehouses.AsEnumerable();
        if (activeOnly) query = query.Where(w => w.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(w => w.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                || w.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<Warehouse>>(query.ToList());
    }

    public Task<Warehouse?> GetWarehouseAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_warehouses.FirstOrDefault(w => w.Id == id));

    public Task<bool> WarehouseCodeExistsAsync(string code, Guid? excludeId, CancellationToken token) =>
        Task.FromResult(_warehouses.Any(w => w.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
            && w.Id != (excludeId ?? Guid.Empty)));

    public Task AddWarehouseAsync(Warehouse warehouse, CancellationToken token) { _warehouses.Add(warehouse); return Task.CompletedTask; }

    public Task AddMovementAsync(StockMovement movement, CancellationToken token)
    {
        movement.Warehouse = _warehouses.First(w => w.Id == movement.WarehouseId);
        movement.Product = _products.First(p => p.Id == movement.ProductId);
        _movements.Add(movement);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StockMovement>> ListMovementsAsync(Guid? warehouseId, Guid? productId, DateTimeOffset? from, DateTimeOffset? to, CancellationToken token)
    {
        var query = _movements.AsEnumerable();
        if (warehouseId.HasValue) query = query.Where(m => m.WarehouseId == warehouseId.Value);
        if (productId.HasValue) query = query.Where(m => m.ProductId == productId.Value);
        if (from.HasValue) query = query.Where(m => m.MovementDate >= from.Value);
        if (to.HasValue) query = query.Where(m => m.MovementDate <= to.Value);
        return Task.FromResult<IReadOnlyList<StockMovement>>(query.OrderByDescending(m => m.MovementDate).ToList());
    }

    public Task<StockBalance?> GetBalanceAsync(Guid warehouseId, Guid productId, CancellationToken token) =>
        Task.FromResult(_balances.FirstOrDefault(b => b.WarehouseId == warehouseId && b.ProductId == productId));

    public Task<IReadOnlyList<StockBalance>> GetBalancesAsync(Guid? warehouseId, Guid? productId, bool belowMinOnly, CancellationToken token)
    {
        var query = _balances.AsEnumerable();
        if (warehouseId.HasValue) query = query.Where(b => b.WarehouseId == warehouseId.Value);
        if (productId.HasValue) query = query.Where(b => b.ProductId == productId.Value);
        foreach (var b in _balances)
        {
            b.Warehouse = _warehouses.First(w => w.Id == b.WarehouseId);
            b.Product = _products.First(p => p.Id == b.ProductId);
        }
        if (belowMinOnly)
            query = query.Where(b => b.Product.MinStockLevel.HasValue && b.Quantity < b.Product.MinStockLevel.Value);
        return Task.FromResult<IReadOnlyList<StockBalance>>(query.ToList());
    }

    public Task AddBalanceAsync(StockBalance balance, CancellationToken token) { _balances.Add(balance); return Task.CompletedTask; }

    public Task AddPendingAsync(PendingStockMovement pending, CancellationToken token)
    {
        pending.Warehouse = _warehouses.First(w => w.Id == pending.WarehouseId);
        pending.Product = _products.First(p => p.Id == pending.ProductId);
        _pending.Add(pending);
        return Task.CompletedTask;
    }

    public Task<PendingStockMovement?> GetPendingAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_pending.FirstOrDefault(p => p.Id == id));

    public Task<IReadOnlyList<PendingStockMovement>> ListPendingAsync(PendingMovementStatus? status, CancellationToken token)
    {
        var query = _pending.AsEnumerable();
        if (status.HasValue) query = query.Where(p => p.Status == status.Value);
        return Task.FromResult<IReadOnlyList<PendingStockMovement>>(query.ToList());
    }

    public Task<Product?> GetProductAsync(Guid id, CancellationToken token) =>
        Task.FromResult(_products.FirstOrDefault(p => p.Id == id));

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token) =>
        Task.FromResult(_boms.FirstOrDefault(b => b.ProductId == productId && b.ValidTo is null));

    public void SeedBalance(Guid warehouseId, Guid productId, decimal quantity)
    {
        var existing = _balances.FirstOrDefault(b => b.WarehouseId == warehouseId && b.ProductId == productId);
        if (existing is not null)
        {
            existing.Quantity = quantity;
            return;
        }
        _balances.Add(new StockBalance
        {
            Id = Guid.CreateVersion7(),
            WarehouseId = warehouseId,
            ProductId = productId,
            Quantity = quantity,
            UnitCost = 10m
        });
    }

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
