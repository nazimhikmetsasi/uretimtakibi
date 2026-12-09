using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    private static readonly ProductionActor Operator = new("operator", true, false);
    private static readonly ProductionActor Supervisor = new("supervisor", false, true);

    [Fact]
    public async Task CorrectingAReportKeepsOriginalAndCountsOnlyLatestRevision()
    {
        var lot = await SelectFirst();
        var original = await Report(lot.Id, 120, 3);
        var correction = new CorrectProduction(_repo.Order.Id, original.Id, 0, Guid.NewGuid(), 102, 3, "Kasa sayımı", Operator);

        var updated = await _service.CorrectAsync(correction, Token);
        var replay = await _service.CorrectAsync(correction, Token);
        var order = Assert.IsType<OrderDetails>(await _service.GetAsync(_repo.Order.Id, Token));

        Assert.Equal(original.Id, updated.Id);
        Assert.Equal(102, order.Good);
        Assert.Equal(3, order.Scrap);
        Assert.Equal(1, replay.Version);
        var history = Assert.Single(updated.Revisions);
        Assert.Equal((120, 102, "Kasa sayımı", "operator"),
            (history.PreviousGood, history.Good, history.Reason, history.ChangedBy));
        Assert.Equal(120, Assert.Single(_repo.Order.PartLots[0].Reports).GoodQuantity);
        var stale = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CorrectAsync(correction with { RequestId = Guid.NewGuid(), Good = 105 }, Token));
        Assert.Equal(ProductionError.Conflict, stale.Error);
    }

    [Fact]
    public async Task OnlyReportOwnerCanCorrectAnOpenReportAndAssignedSupervisorCanCorrectAfterShiftCloses()
    {
        var lot = await SelectFirst();
        var report = await Report(lot.Id, 60, 2);
        var correction = new CorrectProduction(_repo.Order.Id, report.Id, 0, Guid.NewGuid(), 55, 2, "Sayım", Operator);

        var otherOperator = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CorrectAsync(correction with { Actor = Operator with { Id = "other" } }, Token));
        Assert.Equal(ProductionError.Forbidden, otherOperator.Error);

        _repo.Order.Shift.ClosedAt = DateTimeOffset.UtcNow;
        var closed = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CorrectAsync(correction, Token));
        Assert.Equal(ProductionError.Forbidden, closed.Error);

        var unassigned = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CorrectAsync(correction with { Actor = Supervisor }, Token));
        Assert.Equal(ProductionError.Forbidden, unassigned.Error);

        AssignSupervisor();
        var corrected = await _service.CorrectAsync(correction with { Actor = Supervisor }, Token);
        Assert.Equal(55, corrected.Good);
        Assert.Equal("supervisor", Assert.Single(corrected.Revisions).ChangedBy);
    }

    [Fact]
    public async Task MissingProductionAfterClosureUsesOriginalLotAndIsNotDuplicated()
    {
        AssignSupervisor();
        var lot = await SelectFirst();
        var original = await Report(lot.Id, 120, 3);
        var current = Assert.IsType<OrderDetails>(await _service.GetAsync(_repo.Order.Id, Token));
        await _service.CloseAsync(new(_repo.Order.Id, current.ActivityVersion, Supervisor), Token);

        var request = new RecordMissingProduction(_repo.Order.Id, lot.Id, Guid.NewGuid(), 20, 0,
            original.ProducedAt, "Atlanan kasa", Operator);
        var denied = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.RecordMissingAsync(request, Token));
        Assert.Equal(ProductionError.Forbidden, denied.Error);

        var historical = request with { Actor = Supervisor };
        var stored = await _service.RecordMissingAsync(historical, Token);
        var again = await _service.RecordMissingAsync(historical, Token);
        var trace = Assert.IsType<TraceDetails>(await _service.TraceAsync(lot.Code, Token));

        Assert.Equal(stored.Id, again.Id);
        Assert.NotEqual(original.Id, stored.Id);
        Assert.Equal(original.ProducedAt, stored.ProducedAt);
        Assert.True(stored.RecordedAt >= stored.ProducedAt);
        Assert.Equal("Atlanan kasa", stored.EntryReason);
        Assert.Equal("SAC-012", trace.Lot.MaterialCode);
        Assert.Equal(140, trace.Lot.Good);
        Assert.Equal(2, trace.Lot.Reports.Count);
    }

    [Fact]
    public async Task RejectsMissingProductionBeforeLotOpened()
    {
        var lot = await SelectFirst();
        var tooEarly = _repo.Order.PartLots[0].OpenedAt.AddMinutes(-1);
        var invalid = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.RecordMissingAsync(new(_repo.Order.Id, lot.Id, Guid.NewGuid(), 20, 0, tooEarly, "Atlanan kasa", Operator), Token));
        Assert.Equal(ProductionError.InvalidTime, invalid.Error);
        Assert.Empty(_repo.Order.PartLots[0].Reports);
    }

    [Fact]
    public async Task ClosingRequiresAssignedSupervisorAndCurrentReviewThenClosesActiveLot()
    {
        AssignSupervisor();
        var lot = await SelectFirst();
        var before = Assert.IsType<OrderDetails>(await _service.GetAsync(_repo.Order.Id, Token));
        await Report(lot.Id, 20, 0);
        var command = new CloseWorkOrder(_repo.Order.Id, before.ActivityVersion, Supervisor);

        var denied = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            _service.CloseAsync(command with { Actor = Operator }, Token));
        Assert.Equal(ProductionError.Forbidden, denied.Error);
        var stale = await Assert.ThrowsAsync<ProductionRuleException>(() => _service.CloseAsync(command, Token));
        Assert.Equal(ProductionError.Conflict, stale.Error);

        var current = Assert.IsType<OrderDetails>(await _service.GetAsync(_repo.Order.Id, Token));
        var closed = await _service.CloseAsync(command with { ExpectedActivityVersion = current.ActivityVersion }, Token);
        Assert.NotNull(closed.ClosedAt);
        Assert.Equal("supervisor", closed.ClosedBy);
        Assert.Equal(closed.ClosedAt, _repo.Order.PartLots[0].ClosedAt);
        var deniedReport = await Assert.ThrowsAsync<ProductionRuleException>(() => Report(lot.Id, 1, 0));
        Assert.Equal(ProductionError.Closed, deniedReport.Error);
    }

    private void AssignSupervisor() => _repo.Order.Shift.Supervisors.Add(new ShiftSupervisor
    {
        ShiftId = _repo.Order.ShiftId,
        UserId = Supervisor.Id
    });
}
