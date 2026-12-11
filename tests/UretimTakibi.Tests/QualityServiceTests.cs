using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class QualityServiceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task BlockQueuesOnlyProducedLotsFromThatMaterial()
    {
        var data = new RecordingRepository();
        var service = new QualityService(data, TimeProvider.System);

        await service.BlockMaterialAsync(data.Material.Id, "Yüzey kontrolü", "quality", Token);
        await service.BlockMaterialAsync(data.Material.Id, "Yüzey kontrolü", "quality", Token);

        Assert.NotNull(data.Material.BlockedAt);
        Assert.NotNull(data.Produced.Review);
        Assert.Null(data.Produced.Review.Decision);
        Assert.Null(data.Empty.Review);
        Assert.Null(data.Unrelated.Review);
    }

    [Fact]
    public async Task QualityDecisionRecordsReasonAndRejectsAnotherDecision()
    {
        var data = new RecordingRepository();
        var service = new QualityService(data, TimeProvider.System);
        await service.BlockMaterialAsync(data.Material.Id, "Şüpheli sac", "quality", Token);

        await service.DecideAsync(data.Produced.Id, QualityDisposition.Quarantined, "Ölçü dışı", "quality", Token);
        await service.DecideAsync(data.Produced.Id, QualityDisposition.Quarantined, "Ölçü dışı", "quality", Token);

        var decision = data.Produced.Review!;
        Assert.Equal(QualityDisposition.Quarantined, decision.Decision);
        Assert.Equal("Ölçü dışı", decision.DecisionReason);
        Assert.Equal("quality", decision.DecidedBy);
        Assert.NotNull(decision.DecidedAt);

        var error = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.DecideAsync(data.Produced.Id, QualityDisposition.Cleared, "İkinci karar", "quality", Token));
        Assert.Equal(ProductionError.Conflict, error.Error);
    }

    [Fact]
    public async Task BlockRequiresAReasonBeforeChangingLot()
    {
        var data = new RecordingRepository();
        var service = new QualityService(data, TimeProvider.System);

        var error = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.BlockMaterialAsync(data.Material.Id, " ", "quality", Token));

        Assert.Equal(ProductionError.InvalidReason, error.Error);
        Assert.Null(data.Material.BlockedAt);
    }

    private sealed class RecordingRepository : IQualityRepository
    {
        public MaterialLot Material { get; } = new() { Id = Guid.NewGuid(), Code = "SAC-012" };
        public PartLot Produced { get; }
        public PartLot Empty { get; }
        public PartLot Unrelated { get; }

        public RecordingRepository()
        {
            Produced = Lot("PARÇA-101", Material);
            Empty = Lot("PARÇA-102", Material);
            Unrelated = Lot("PARÇA-103", new() { Id = Guid.NewGuid(), Code = "SAC-013" });
            foreach (var lot in new[] { Produced, Unrelated })
                lot.Reports.Add(new ProductionReport { Id = Guid.NewGuid(), PartLotId = lot.Id, GoodQuantity = 5, RecordedBy = "operator" });
        }

        private static PartLot Lot(string code, MaterialLot material) => new()
        {
            Id = Guid.NewGuid(),
            Code = code,
            MaterialLotId = material.Id,
            MaterialLot = material,
            OpenedBy = "operator"
        };

        public Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken token)
            => Task.FromResult<IReadOnlyList<MaterialLot>>([Material]);
        public Task<IReadOnlyList<QualityReviewItem>> ListReviewsAsync(CancellationToken token)
            => Task.FromResult<IReadOnlyList<QualityReviewItem>>([]);

        public Task BlockAsync(Guid materialId, Action<MaterialLot, IReadOnlyList<PartLot>> apply, CancellationToken token)
        {
            var affected = new[] { Produced, Empty, Unrelated }
                .Where(lot => lot.MaterialLotId == materialId && lot.Reports.Count != 0).ToArray();
            apply(Material, affected);
            return Task.CompletedTask;
        }

        public Task DecideAsync(Guid partLotId, Action<PartLotReview> apply, CancellationToken token)
        {
            apply(Produced.Review ?? throw new InvalidOperationException());
            return Task.CompletedTask;
        }
    }
}
