using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    private readonly MemoryRepository _repo = new();
    private readonly ProductionService _service;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ProductionServiceTests() => _service = new ProductionService(_repo, TimeProvider.System);

    [Fact]
    public async Task SwitchingMaterialKeepsEachPartsOriginalSource()
    {
        var first = await SelectFirst();
        await Report(first.Id, 120, 3);
        var switchRequest = new SelectMaterial(_repo.Order.Id, _repo.Second.Id, first.Id, Guid.NewGuid(), "operator");
        var second = await _service.SelectMaterialAsync(switchRequest, Token);
        var replay = await _service.SelectMaterialAsync(switchRequest, Token);
        var trace = Assert.IsType<TraceDetails>(await _service.TraceAsync(first.Code, Token));

        Assert.Equal(second.Id, replay.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("SAC-012", trace.Lot.MaterialCode);
        Assert.Equal("UE-024", trace.Order.Number);
        Assert.Equal("VARDIYA-01", trace.Order.Shift);
        Assert.Equal(120, Assert.Single(trace.Lot.Reports).Good);
        Assert.NotNull(trace.Lot.ClosedAt);
        Assert.Equal("SAC-013", second.MaterialCode);
    }

    [Fact]
    public async Task RetryingTheSameReportDoesNotAddPieces()
    {
        var lot = await SelectFirst();
        var request = new RecordProduction(_repo.Order.Id, lot.Id, Guid.NewGuid(), 95, 2, "operator");

        var first = await _service.RecordAsync(request, Token);
        var retry = await _service.RecordAsync(request, Token);
        await Report(lot.Id, 20, 0);
        var trace = Assert.IsType<TraceDetails>(await _service.TraceAsync(lot.Code, Token));

        Assert.Equal(first.Id, retry.Id);
        Assert.Equal(115, trace.Lot.Reports.Sum(report => report.Good));
        Assert.Equal(2, trace.Lot.Reports.Count);
        var conflict = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.RecordAsync(request with { Good = 94 }, Token));
        Assert.Equal(ProductionError.Conflict, conflict.Error);
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(1, -2)]
    [InlineData(0, 0)]
    public async Task RejectsInvalidProductionQuantities(int good, int scrap)
    {
        var lot = await SelectFirst();
        var error = await Assert.ThrowsAsync<ProductionRuleException>(() => Report(lot.Id, good, scrap));
        Assert.Equal(ProductionError.InvalidQuantity, error.Error);
    }

    [Fact]
    public async Task BlocksStaleLotSelectionAndNewReportsAgainstClosedLot()
    {
        var first = await SelectFirst();
        await _service.SelectMaterialAsync(new(_repo.Order.Id, _repo.Second.Id, first.Id, Guid.NewGuid(), "operator"), Token);

        var stale = await Assert.ThrowsAsync<ProductionRuleException>(() => SelectFirst());
        var closed = await Assert.ThrowsAsync<ProductionRuleException>(() => Report(first.Id, 5, 0));
        Assert.Equal(ProductionError.Conflict, stale.Error);
        Assert.Equal(ProductionError.Closed, closed.Error);
    }

    [Fact]
    public async Task BlockedMaterialDoesNotOpenAPartLot()
    {
        _repo.First.BlockedAt = DateTimeOffset.UtcNow;
        var error = await Assert.ThrowsAsync<ProductionRuleException>(() => SelectFirst());
        Assert.Equal(ProductionError.BlockedMaterial, error.Error);
        Assert.Empty(_repo.Order.PartLots);
    }

    private Task<LotDetails> SelectFirst()
        => _service.SelectMaterialAsync(new(_repo.Order.Id, _repo.First.Id, null, Guid.NewGuid(), "operator"), Token);

    private Task<ReportDetails> Report(Guid lotId, int good, int scrap)
        => _service.RecordAsync(new(_repo.Order.Id, lotId, Guid.NewGuid(), good, scrap, "operator"), Token);

    private sealed class MemoryRepository(string? externalOrderNumber = null) : IProductionRepository
    {
        public List<Shift> PlannedShifts { get; } = [];
        public MaterialLot First { get; } = new() { Id = Guid.NewGuid(), Code = "SAC-012" };
        public MaterialLot Second { get; } = new() { Id = Guid.NewGuid(), Code = "SAC-013" };
        public WorkOrder Order { get; } = new()
        {
            Id = Guid.NewGuid(),
            Number = "UE-024",
            ExternalOrderNumber = externalOrderNumber,
            TargetQuantity = 500,
            Line = new() { Code = "PRES-01", Name = "Örnek pres" },
            Product = new() { Code = "P-01", Name = "Sac destek parçası" },
            Shift = new() { Id = Guid.NewGuid(), Code = "VARDIYA-01" }
        };

        public Task<IReadOnlyList<WorkOrder>> ListAsync(CancellationToken token) => Task.FromResult<IReadOnlyList<WorkOrder>>([Order]);
        public Task<WorkOrder?> GetOrderAsync(Guid id, CancellationToken token) => Task.FromResult(id == Order.Id ? Order : null);
        public Task<WorkOrder?> FindOrderByLotAsync(string code, CancellationToken token)
            => Task.FromResult(Order.PartLots.Any(lot => lot.Code == code) ? Order : null);
        public Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken token) => Task.FromResult<IReadOnlyList<MaterialLot>>([First, Second]);
        public Task<MaterialLot?> GetMaterialAsync(Guid id, CancellationToken token) => Task.FromResult(new[] { First, Second }.SingleOrDefault(lot => lot.Id == id));
        public Task<IReadOnlyDictionary<Guid, long>> GetShippedLotQuantitiesAsync(Guid orderId, CancellationToken token) =>
            Task.FromResult<IReadOnlyDictionary<Guid, long>>(new Dictionary<Guid, long>());

        public Task<PartLotReview?> GetReviewAsync(Guid id, CancellationToken token)
            => Task.FromResult(Order.PartLots.SingleOrDefault(lot => lot.Id == id)?.Review);
        public Task<Shift?> FindPlannedShiftAsync(Guid lineId, DateTimeOffset producedAt, CancellationToken token)
            => Task.FromResult(PlannedShifts.SingleOrDefault(shift => shift.LineId == lineId
                && shift.Plans.MaxBy(plan => plan.Version) is { } plan
                && plan.StartsAt <= producedAt && producedAt < plan.EndsAt));
        public Task<bool> HasPlannedShiftsAsync(Guid lineId, CancellationToken token)
            => Task.FromResult(PlannedShifts.Any(shift => shift.LineId == lineId));
        public Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken token)
            => Task.FromResult(PlannedShifts.Any(shift => shift.LineId == lineId
                && shift.Supervisors.Any(item => item.UserId == actorId)));
        public Task<TResult> ChangeAsync<TResult>(Guid id, Func<WorkOrder, CancellationToken, Task<TResult>> change, CancellationToken token)
            => change(Order, token);
    }
}
