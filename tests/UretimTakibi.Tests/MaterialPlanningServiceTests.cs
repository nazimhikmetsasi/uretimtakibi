using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class MaterialPlanningServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExplodesAllLevelsUsesSharedStockAndCarriesMinimumPurchaseSurplusForward()
    {
        var finished = Product("M-01", ProductType.Finished);
        var semi = Product("Y-01", ProductType.SemiFinished);
        var raw = Product("H-01", ProductType.RawMaterial, ProductUnit.Kg);
        raw.MinimumPurchaseQuantity = 20m;
        raw.ProcurementLeadDays = 3;

        var service = Service(new(
            [new(finished.Id, Today.AddDays(7), 1m), new(finished.Id, Today.AddDays(5), 6m)],
            [finished, semi, raw],
            [new(finished.Id, semi.Id, 2m), new(finished.Id, raw.Id, 1m), new(semi.Id, raw.Id, 3m)],
            [new(finished.Id, 2m), new(semi.Id, 1m), new(raw.Id, 8m)]));

        var plan = await service.RunAsync(Today.AddDays(10), Token);
        Assert.Equal(2, plan.DemandCount);
        Assert.Empty(plan.MissingBoms);
        Assert.Collection(plan.Requirements, row =>
        {
            Assert.Equal(Today.AddDays(5), row.NeededOn);
            Assert.Equal(25m, row.GrossQuantity);
            Assert.Equal(8m, row.CoveredQuantity);
            Assert.Equal(17m, row.NetQuantity);
            Assert.Equal(20m, row.PurchaseQuantity);
            Assert.Equal(Today.AddDays(2), row.OrderBy);
        }, row =>
        {
            Assert.Equal(Today.AddDays(7), row.NeededOn);
            Assert.Equal(7m, row.GrossQuantity);
            Assert.Equal(3m, row.CoveredQuantity);
            Assert.Equal(4m, row.NetQuantity);
            Assert.Equal(20m, row.PurchaseQuantity);
            Assert.Equal(Today.AddDays(4), row.OrderBy);
        });
    }

    [Fact]
    public async Task ReportsMissingBomOnlyForUncoveredDemandAndDoesNotGuessAnOrderDate()
    {
        var missing = Product("M-X", ProductType.Finished);
        var covered = Product("M-A", ProductType.Finished);
        var raw = Product("H-01", ProductType.RawMaterial);
        var service = Service(new(
            [new(missing.Id, Today, 4m), new(covered.Id, Today, 3m), new(raw.Id, Today, 1.1m)],
            [missing, covered, raw], [], [new(missing.Id, 1m), new(covered.Id, 3m)]));

        var result = await service.RunAsync(Today, Token);
        var issue = Assert.Single(result.MissingBoms);
        Assert.Equal("M-X", issue.Code);
        Assert.Equal(3m, issue.UncoveredQuantity);
        var row = Assert.Single(result.Requirements);
        Assert.Equal(1.1m, row.NetQuantity);
        Assert.Equal(2m, row.PurchaseQuantity);
        Assert.Null(row.OrderBy);
    }

    [Fact]
    public async Task RejectsReachableBomLoopAndIgnoresUnrelatedLoop()
    {
        var first = Product("Y-01", ProductType.SemiFinished);
        var second = Product("Y-02", ProductType.SemiFinished);
        var raw = Product("H-01", ProductType.RawMaterial);
        var input = new MrpInputs([new(raw.Id, Today, 1)], [first, second, raw],
            [new(first.Id, second.Id, 1m), new(second.Id, first.Id, 1m)], []);

        var healthy = await Service(input).RunAsync(Today, Token);
        Assert.Single(healthy.Requirements);
        var service = Service(input with { Demand = [new(first.Id, Today, 1m)] });
        var error = await Assert.ThrowsAsync<ProductionRuleException>(() => service.RunAsync(Today, Token));
        Assert.Equal(ProductionError.Conflict, error.Error);
        Assert.Contains("Y-01", error.Message);
    }

    [Fact]
    public async Task RejectsInvalidSettingsAndStoresZeroLeadTime()
    {
        var material = Product("H-01", ProductType.RawMaterial);
        var other = Product("M-01", ProductType.Finished);
        var service = Service(new([], [material, other], [], []));

        await Assert.ThrowsAsync<ProductionRuleException>(() => service.SaveMaterialSettingsAsync(material.Id, 1.5m, 2, Token));
        await Assert.ThrowsAsync<ProductionRuleException>(() => service.SaveMaterialSettingsAsync(material.Id, 2m, -1, Token));
        await Assert.ThrowsAsync<ProductionRuleException>(() => service.SaveMaterialSettingsAsync(other.Id, 2m, 1, Token));
        await service.SaveMaterialSettingsAsync(material.Id, 15m, 0, Token);

        var settings = Assert.Single(await service.ListMaterialSettingsAsync(Token));
        Assert.Equal(15m, settings.MinimumPurchaseQuantity);
        Assert.Equal(0, settings.ProcurementLeadDays);
    }

    private static Product Product(string code, ProductType type, ProductUnit unit = ProductUnit.Piece) =>
        new() { Id = Guid.NewGuid(), Code = code, Name = code, Type = type, Unit = unit };

    private static MaterialPlanningService Service(MrpInputs input) => new(new MrpTestRepository(input), new FixedClock());

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);
    }

    private sealed class MrpTestRepository(MrpInputs input) : IMaterialPlanningRepository
    {
        public Task<MrpInputs> ReadInputsAsync(DateOnly through, DateTimeOffset asOf, CancellationToken token) =>
            Task.FromResult(input);

        public Task<IReadOnlyList<Product>> ListRawMaterialsAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Product>>(input.Products.Where(item => item.Type == ProductType.RawMaterial).ToArray());

        public Task<Product?> GetRawMaterialAsync(Guid id, CancellationToken token) =>
            Task.FromResult(input.Products.FirstOrDefault(item => item.Id == id && item.Type == ProductType.RawMaterial));

        public Task SaveAsync(CancellationToken token) => Task.CompletedTask;
    }
}
