using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ProductServiceTests
{
    private readonly InMemoryProductRepository _repo = new();
    private readonly ProductService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ProductServiceTests() => _service = new ProductService(_repo, TimeProvider.System);

    [Fact]
    public async Task CreateAndGet()
    {
        var id = await _service.CreateAsync(new SaveProduct("P-100", "Test Mamul", ProductType.Finished,
            ProductUnit.Piece, 1.5m, "Metal", "8690000000001", 2m, 10m), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.NotNull(detail);
        Assert.Equal("P-100", detail.Code);
        Assert.Equal("Test Mamul", detail.Name);
        Assert.Equal(ProductType.Finished, detail.Type);
        Assert.Equal(ProductUnit.Piece, detail.Unit);
        Assert.Equal(1.5m, detail.Weight);
        Assert.Equal("Metal", detail.Category);
        Assert.Equal("8690000000001", detail.Barcode);
        Assert.Equal(10m, detail.UnitCost);
    }

    [Fact]
    public async Task SharedRawMaterialAcrossBomBranchesDoesNotCountAsACycle()
    {
        var finished = await _service.CreateAsync(new("M-D", "Mamul", ProductType.Finished, ProductUnit.Piece,
            null, null, null, 1m, null), Token);
        var semi = await _service.CreateAsync(new("Y-D", "Yarı mamul", ProductType.SemiFinished, ProductUnit.Piece,
            null, null, null, 1m, null), Token);
        var raw = await _service.CreateAsync(new("H-D", "Hammadde", ProductType.RawMaterial, ProductUnit.Kg,
            null, null, null, 0m, null), Token);
        await _service.CreateBomAsync(semi, [new(raw, 2m, 1, null)], "test", token: Token);

        var bom = await _service.CreateBomAsync(finished, [new(semi, 1m, 1, null), new(raw, 1m, 2, null)],
            "test", token: Token);
        Assert.NotEqual(Guid.Empty, bom);
    }

    [Fact]
    public async Task DuplicateCodeThrows()
    {
        await _service.CreateAsync(new SaveProduct("DUP", "Ürün 1", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("DUP", "Ürün 2", ProductType.RawMaterial,
                ProductUnit.Kg, null, null, null, 0m, 3m), Token));
        Assert.Contains("DUP", ex.Message);
    }

    [Fact]
    public async Task DuplicateBarcodeThrows()
    {
        await _service.CreateAsync(new SaveProduct("BC-1", "Ürün A", ProductType.Finished,
            ProductUnit.Piece, null, null, "BARCODE1", 2m, null), Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("BC-2", "Ürün B", ProductType.Finished,
                ProductUnit.Piece, null, null, "BARCODE1", 2m, null), Token));
        Assert.Contains("BARCODE1", ex.Message);
    }

    [Fact]
    public async Task UpdateChangesFields()
    {
        var id = await _service.CreateAsync(new SaveProduct("UPD", "Eski", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);
        await _service.UpdateAsync(id, new SaveProduct("UPD", "Yeni", ProductType.SemiFinished,
            ProductUnit.Kg, 2.5m, "Plastik", "9900001", 3m, 15m), Token);
        var detail = await _service.GetAsync(id, Token);

        Assert.Equal("Yeni", detail!.Name);
        Assert.Equal(ProductType.SemiFinished, detail.Type);
        Assert.Equal(ProductUnit.Kg, detail.Unit);
        Assert.Equal(2.5m, detail.Weight);
        Assert.Equal(15m, detail.UnitCost);
    }

    [Fact]
    public async Task CreateBomWithTwoComponents()
    {
        var rawA = await _service.CreateAsync(new SaveProduct("HAM-A", "Sac A", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var rawB = await _service.CreateAsync(new SaveProduct("HAM-B", "Sac B", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 8m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("MAM-1", "Mamul 1", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        var bomId = await _service.CreateBomAsync(finished,
            [new BomLineInput(rawA, 2m, 1, null), new BomLineInput(rawB, 1.5m, 2, null)],
            "vardiya", null, Token);

        var detail = await _service.GetAsync(finished, Token);
        Assert.NotNull(detail!.ActiveBom);
        Assert.Equal(1, detail.ActiveBom.Version);
        Assert.Equal(2, detail.ActiveBom.Lines.Count);
    }

    [Fact]
    public async Task BomVersioningClosesOldVersion()
    {
        var raw = await _service.CreateAsync(new SaveProduct("HAM-V", "Hammadde", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 10m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("MAM-V", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(finished, [new BomLineInput(raw, 1m, 1, null)], "user1", null, Token);
        await _service.CreateBomAsync(finished, [new BomLineInput(raw, 2m, 1, null)], "user2", "v2", Token);

        var detail = await _service.GetAsync(finished, Token);
        Assert.NotNull(detail!.ActiveBom);
        Assert.Equal(2, detail.ActiveBom.Version);
        Assert.Equal(2, detail.BomHistory.Count);
        Assert.NotNull(detail.BomHistory.First(h => h.Version == 1).ValidTo);
    }

    [Fact]
    public async Task RawMaterialCannotHaveBom()
    {
        var raw = await _service.CreateAsync(new SaveProduct("HAM-X", "Hammadde X", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var raw2 = await _service.CreateAsync(new SaveProduct("HAM-Y", "Hammadde Y", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 3m), Token);

        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateBomAsync(raw, [new BomLineInput(raw2, 1m, 1, null)], "user", null, Token));
        Assert.Contains("Hammadde", ex.Message);
    }

    [Fact]
    public async Task CyclicBomThrows()
    {
        var a = await _service.CreateAsync(new SaveProduct("SEMI-A", "Yarı A", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);
        var b = await _service.CreateAsync(new SaveProduct("SEMI-B", "Yarı B", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);

        await _service.CreateBomAsync(a, [new BomLineInput(b, 1m, 1, null)], "user", null, Token);
        var ex = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateBomAsync(b, [new BomLineInput(a, 1m, 1, null)], "user", null, Token));
        Assert.Contains("Döngüsel", ex.Message);
    }

    [Fact]
    public async Task CostCalculationSingleLevel()
    {
        var rawA = await _service.CreateAsync(new SaveProduct("C-HAM-A", "Ham A", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 5m), Token);
        var rawB = await _service.CreateAsync(new SaveProduct("C-HAM-B", "Ham B", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 8m), Token);
        var finished = await _service.CreateAsync(new SaveProduct("C-MAM", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(finished,
            [new BomLineInput(rawA, 2m, 1, null), new BomLineInput(rawB, 1.5m, 2, null)],
            "user", null, Token);

        var cost = await _service.CalculateCostAsync(finished, Token);
        Assert.NotNull(cost);
        // 5*2 + 8*1.5 = 10 + 12 = 22
        Assert.Equal(22m, cost.LineCost);
        Assert.Equal(2, cost.Children.Count);
    }

    [Fact]
    public async Task CostCalculationNestedBom()
    {
        var rawX = await _service.CreateAsync(new SaveProduct("N-HAM", "Hammadde", ProductType.RawMaterial,
            ProductUnit.Kg, null, null, null, 0m, 4m), Token);
        var semi = await _service.CreateAsync(new SaveProduct("N-SEMI", "Yarı Mamul", ProductType.SemiFinished,
            ProductUnit.Piece, null, null, null, 0m, null), Token);
        var finished = await _service.CreateAsync(new SaveProduct("N-MAM", "Mamul", ProductType.Finished,
            ProductUnit.Piece, null, null, null, 2m, null), Token);

        await _service.CreateBomAsync(semi, [new BomLineInput(rawX, 3m, 1, null)], "user", null, Token);
        // semi cost = 4 * 3 = 12
        await _service.CreateBomAsync(finished, [new BomLineInput(semi, 2m, 1, null)], "user", null, Token);
        // finished cost = 12 * 2 = 24

        var cost = await _service.CalculateCostAsync(finished, Token);
        Assert.NotNull(cost);
        Assert.Equal(24m, cost.LineCost);
        Assert.Single(cost.Children);
        Assert.Equal(12m, cost.Children[0].UnitCost);
    }

    [Fact]
    public async Task EmptyCodeThrows()
    {
        await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CreateAsync(new SaveProduct("", "Ürün", ProductType.Finished,
                ProductUnit.Piece, null, null, null, 2m, null), Token));
    }
}

internal sealed class InMemoryProductRepository : IProductRepository
{
    private readonly List<Product> _products = [];
    private readonly List<BomHeader> _boms = [];

    public Task<IReadOnlyList<Product>> ListAsync(string? search, ProductType? typeFilter, CancellationToken token)
    {
        IEnumerable<Product> q = _products;
        if (typeFilter is not null) q = q.Where(p => p.Type == typeFilter);
        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Code.Contains(search, StringComparison.OrdinalIgnoreCase)
                           || p.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult<IReadOnlyList<Product>>(q.ToList());
    }

    public Task<Product?> GetAsync(Guid id, CancellationToken token)
        => Task.FromResult(_products.SingleOrDefault(p => p.Id == id));

    public Task<bool> CodeExistsAsync(string code, Guid? excludeId, CancellationToken token)
        => Task.FromResult(_products.Any(p => p.Code == code && (excludeId is null || p.Id != excludeId)));

    public Task<bool> BarcodeExistsAsync(string barcode, Guid? excludeId, CancellationToken token)
        => Task.FromResult(_products.Any(p => p.Barcode == barcode && (excludeId is null || p.Id != excludeId)));

    public Task AddAsync(Product product, CancellationToken token) { _products.Add(product); return Task.CompletedTask; }

    public Task AddBomAsync(BomHeader bom, CancellationToken token)
    {
        foreach (var line in bom.Lines)
        {
            line.Component = _products.Single(p => p.Id == line.ComponentId);
        }
        _boms.Add(bom);
        return Task.CompletedTask;
    }

    public Task<BomHeader?> GetActiveBomAsync(Guid productId, CancellationToken token)
        => Task.FromResult(_boms.SingleOrDefault(b => b.ProductId == productId && b.ValidTo == null));

    public Task<IReadOnlyList<BomHeader>> GetBomHistoryAsync(Guid productId, CancellationToken token)
        => Task.FromResult<IReadOnlyList<BomHeader>>(_boms.Where(b => b.ProductId == productId)
            .OrderByDescending(b => b.Version).ToList());

    public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
}
