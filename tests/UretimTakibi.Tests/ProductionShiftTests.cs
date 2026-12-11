using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed partial class ProductionServiceTests
{
    [Fact]
    public async Task ReportsStayWithTheirActualShiftAcrossBoundaryAndReplay()
    {
        var boundary = new DateTimeOffset(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);
        var dayShift = PlanShift(_repo.Order.Shift, boundary.AddHours(-8), boundary, Supervisor.Id);
        var nightShift = PlanShift(new Shift { Id = Guid.NewGuid(), Code = "GECE" }, boundary, boundary.AddHours(8), "night-lead");
        var clock = new ShiftTestClock(boundary.AddMinutes(-5));
        var service = new ProductionService(_repo, clock);
        var lot = await service.SelectMaterialAsync(new(_repo.Order.Id, _repo.First.Id, null, Guid.NewGuid(), Operator.Id), Token);
        var dayCommand = new RecordProduction(_repo.Order.Id, lot.Id, Guid.NewGuid(), 10, 1, Operator.Id) { ExpectedShiftId = dayShift.Id };
        var first = await service.RecordAsync(dayCommand, Token);

        clock.Now = boundary;
        dayShift.ClosedAt = boundary;
        var stale = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.RecordAsync(dayCommand with { RequestId = Guid.NewGuid() }, Token));
        Assert.Equal(ProductionError.Conflict, stale.Error);
        var second = await service.RecordAsync(dayCommand with { RequestId = Guid.NewGuid(), ExpectedShiftId = nightShift.Id }, Token);
        var repeated = await service.RecordAsync(dayCommand, Token);
        var correction = new CorrectProduction(_repo.Order.Id, first.Id, 0, Guid.NewGuid(), 9, 2, "Sayım", Operator);
        var operatorError = await Assert.ThrowsAsync<ProductionRuleException>(() => service.CorrectAsync(correction, Token));
        Assert.Equal(ProductionError.Forbidden, operatorError.Error);
        await service.CorrectAsync(correction with { Actor = Supervisor }, Token);

        var nightError = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.CorrectAsync(correction with { ReportId = second.Id, Actor = Supervisor }, Token));
        Assert.Equal(ProductionError.Forbidden, nightError.Error);

        var reports = _repo.Order.PartLots[0].Reports;
        Assert.Equal(first.Id, repeated.Id);
        Assert.Equal(dayShift.Id, reports.Single(item => item.Id == first.Id).ShiftId);
        Assert.Equal(nightShift.Id, reports.Single(item => item.Id == second.Id).ShiftId);
        Assert.Null(_repo.Order.PartLots[0].ClosedAt);
    }

    [Fact]
    public async Task LateReportFindsPastShiftAndValidatesItsSupervisor()
    {
        var boundary = new DateTimeOffset(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        PlanShift(_repo.Order.Shift, boundary.AddHours(-8), boundary, Supervisor.Id);
        var nightShift = PlanShift(new Shift { Id = Guid.NewGuid(), Code = "AKSAM" }, boundary, boundary.AddHours(8), "night-lead");
        var clock = new ShiftTestClock(boundary.AddMinutes(-10));
        var service = new ProductionService(_repo, clock);
        var lot = await service.SelectMaterialAsync(new(_repo.Order.Id, _repo.First.Id, null, Guid.NewGuid(), Operator.Id), Token);
        nightShift.ClosedAt = boundary.AddHours(8);
        clock.Now = boundary.AddHours(10);
        var command = new RecordMissingProduction(_repo.Order.Id, lot.Id, Guid.NewGuid(), 8, 0,
            boundary.AddHours(1), "Sayaç kaydı", Supervisor);

        var wrongShift = await Assert.ThrowsAsync<ProductionRuleException>(() => service.RecordMissingAsync(command, Token));
        Assert.Equal(ProductionError.Forbidden, wrongShift.Error);
        var authorized = command with { Actor = Supervisor with { Id = "night-lead" } };
        var report = await service.RecordMissingAsync(authorized, Token);
        Assert.Equal(report.Id, (await service.RecordMissingAsync(authorized, Token)).Id);
        Assert.Equal(nightShift.Id, Assert.Single(_repo.Order.PartLots[0].Reports).ShiftId);
        Assert.Equal(command.ProducedAt, report.ProducedAt);
        Assert.Equal(clock.Now, report.RecordedAt);

        var gapError = await Assert.ThrowsAsync<ProductionRuleException>(() =>
            service.RecordAsync(new(_repo.Order.Id, lot.Id, Guid.NewGuid(), 1, 0, Operator.Id), Token));
        Assert.Equal(ProductionError.InvalidTime, gapError.Error);
        Assert.Single(_repo.Order.PartLots[0].Reports);
    }

    private Shift PlanShift(Shift shift, DateTimeOffset start, DateTimeOffset end, string supervisor)
    {
        shift.LineId = _repo.Order.LineId;
        shift.Plans.Add(new ShiftPlan
        {
            Id = Guid.NewGuid(),
            ShiftId = shift.Id,
            Version = 1,
            StartsAt = start,
            EndsAt = end,
            ChangedBy = supervisor
        });
        shift.Supervisors.Add(new ShiftSupervisor { ShiftId = shift.Id, UserId = supervisor });
        _repo.PlannedShifts.Add(shift);
        return shift;
    }

    private sealed class ShiftTestClock(DateTimeOffset initial) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = initial;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
