using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ShiftSchedulingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 21, 45, 0, TimeSpan.Zero);
    private static readonly ProductionActor Supervisor = new("supervisor", false, true);
    private static readonly ProductionActor Operator = new("operator", true, false);
    private readonly ShiftStore store = new();

    [Fact]
    public async Task Overnight_template_is_copied_and_past_plan_revision_keeps_both_snapshots()
    {
        var service = Service();
        var template = await service.CreateTemplateAsync(store.LineId, "Gece", new(22, 0), 480,
            [new(120, 150)], Supervisor, Cancellation);
        var shiftId = await service.OpenAsync(store.LineId, template, new(2026, 12, 8), null, Supervisor, Cancellation);
        var shift = Assert.Single(store.Shifts);
        var initial = Assert.Single(shift.Plans);
        Assert.Equal(new DateTimeOffset(2026, 12, 8, 19, 0, 0, TimeSpan.Zero), initial.StartsAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 3, 0, 0, TimeSpan.Zero), initial.EndsAt);
        store.HasOpenOrders = true;
        await Rule(ProductionError.Conflict, () => service.CloseAsync(store.LineId, shiftId, 1, Supervisor, Cancellation));
        Assert.Null(shift.ClosedAt);
        store.HasOpenOrders = false;
        await service.CloseAsync(store.LineId, shiftId, 1, Supervisor, Cancellation);
        await service.ReviseAsync(store.LineId, shiftId, 1, initial.StartsAt, initial.EndsAt,
            [new(140, 160)], "Vardiya fişine göre düzeltildi.", Supervisor, Cancellation);

        var revision = shift.Plans.Single(plan => plan.Version == 2);
        Assert.Equal((120, 150), (initial.Breaks.Single().FromMinute, initial.Breaks.Single().ToMinute));
        Assert.Equal((140, 160), (revision.Breaks.Single().FromMinute, revision.Breaks.Single().ToMinute));
        Assert.Equal(Supervisor.Id, revision.ChangedBy);
        Assert.Equal(Now, revision.ChangedAt);
        Assert.Equal("Vardiya fişine göre düzeltildi.", revision.Reason);
        Assert.Equal(Now, shift.ClosedAt);
        await Rule(ProductionError.Conflict, () => service.ReviseAsync(store.LineId, shiftId, 1,
            initial.StartsAt, initial.EndsAt, [], "Eski sürüm", Supervisor, Cancellation));
    }

    [Fact]
    public async Task Plan_rejects_overlap_invalid_breaks_and_unassigned_supervisor()
    {
        var service = Service();
        await Rule(ProductionError.InvalidTime, () => service.CreateTemplateAsync(store.LineId,
            "Çakışan mola", new(8, 0), 480, [new(30, 70), new(60, 80)], Supervisor, Cancellation));
        await Rule(ProductionError.InvalidTime, () => service.CreateTemplateAsync(store.LineId,
            "Vardiya dışı mola", new(8, 0), 480, [new(470, 490)], Supervisor, Cancellation));
        var template = await service.CreateTemplateAsync(store.LineId, "Sabah", new(8, 0), 480, [], Supervisor, Cancellation);
        var shiftId = await service.OpenAsync(store.LineId, template, new(2026, 12, 10), null, Supervisor, Cancellation);
        var overlap = await service.CreateTemplateAsync(store.LineId, "Ara", new(15, 0), 120, [], Supervisor, Cancellation);
        await Rule(ProductionError.Conflict, () => service.OpenAsync(store.LineId, overlap, new(2026, 12, 10), null, Supervisor, Cancellation));
        var adjacent = await service.CreateTemplateAsync(store.LineId, "Akşam", new(16, 0), 240, [], Supervisor, Cancellation);
        await service.OpenAsync(store.LineId, adjacent, new(2026, 12, 10), null, Supervisor, Cancellation);

        var shift = store.Shifts[0];
        var plan = Assert.Single(shift.Plans);
        await Rule(ProductionError.Forbidden, () => service.ReviseAsync(store.LineId, shiftId, 1, plan.StartsAt,
            plan.EndsAt, [], "Yetkisiz deneme", new("another", false, true), Cancellation));
        await Rule(ProductionError.InvalidReason, () => service.ReviseAsync(store.LineId, shiftId, 1, plan.StartsAt,
            plan.EndsAt, [new(60, 65)], " ", Supervisor, Cancellation));
        Assert.Single(shift.Plans);
    }

    [Fact]
    public async Task Legacy_shift_can_take_a_template_without_replacing_its_identity()
    {
        var service = Service();
        var legacy = new Shift { Id = Guid.NewGuid(), Code = "VARDIYA-01", LineId = store.LineId };
        legacy.Supervisors.Add(new() { ShiftId = legacy.Id, UserId = Supervisor.Id });
        store.Shifts.Add(legacy);
        var template = await service.CreateTemplateAsync(store.LineId, "Sabah", new(8, 0), 480, [], Supervisor, Cancellation);
        var id = await service.OpenAsync(store.LineId, template, new(2026, 12, 10), legacy.Id, Supervisor, Cancellation);
        Assert.Equal(legacy.Id, id);
        Assert.Same(legacy, Assert.Single(store.Shifts));
        Assert.Single(legacy.Plans);
        await Rule(ProductionError.Conflict, () => service.OpenAsync(store.LineId, template, new(2026, 12, 11), id, Supervisor, Cancellation));
    }

    [Fact]
    public async Task Line_downtime_prevents_double_start_and_overlapping_backfill()
    {
        var clock = new ShiftClock(Now);
        var service = Service(clock);
        var requestId = Guid.NewGuid();
        var id = await service.StartDowntimeAsync(store.LineId, requestId, DowntimeCause.Breakdown, null, Operator, Cancellation);
        var repeated = await service.StartDowntimeAsync(store.LineId, requestId, DowntimeCause.Breakdown, null, Operator, Cancellation);
        Assert.Equal(id, repeated);
        await Rule(ProductionError.Conflict, () => service.StartDowntimeAsync(store.LineId,
            Guid.NewGuid(), DowntimeCause.Setup, null, Operator, Cancellation));
        await Rule(ProductionError.Conflict, () => service.StartDowntimeAsync(store.LineId,
            requestId, DowntimeCause.Setup, null, Operator, Cancellation));

        clock.UtcNow = Now.AddHours(4);
        await Rule(ProductionError.Conflict, () => service.RecordMissingDowntimeAsync(store.LineId,
            Guid.NewGuid(), Now.AddMinutes(-10), Now.AddMinutes(10), DowntimeCause.MaterialWait, null, "Geç bildirim", Operator, Cancellation));
        await service.StopDowntimeAsync(store.LineId, id, Operator, Cancellation);
        clock.UtcNow = Now.AddHours(5);
        await service.StopDowntimeAsync(store.LineId, id, Operator, Cancellation);
        var downtime = Assert.Single(store.Downtimes);
        Assert.Equal(Now.AddHours(4), downtime.EndedAt);
        Assert.Equal(Operator.Id, downtime.EndedBy);

        await service.RecordMissingDowntimeAsync(store.LineId, Guid.NewGuid(), Now.AddMinutes(-30), Now,
            DowntimeCause.MaterialWait, null, "Vardiya defterinden eklendi.", Operator, Cancellation);
        Assert.Equal(2, store.Downtimes.Count);
        await Rule(ProductionError.InvalidTime, () => service.RecordMissingDowntimeAsync(store.LineId,
            Guid.NewGuid(), Now.AddHours(5), Now.AddHours(6), DowntimeCause.Setup, null, "İleri zaman", Operator, Cancellation));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private ShiftSchedulingService Service(ShiftClock? clock = null) => new(store, clock ?? new(Now));

    private static async Task Rule(ProductionError expected, Func<Task> action)
        => Assert.Equal(expected, (await Assert.ThrowsAsync<ProductionRuleException>(action)).Error);

    private sealed class ShiftClock(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    private sealed class ShiftStore : IShiftSchedulingRepository
    {
        public Guid LineId { get; } = Guid.NewGuid();
        public List<Shift> Shifts { get; } = [];
        public bool HasOpenOrders { get; set; }
        public List<ShiftTemplate> Templates { get; } = [];
        public List<LineDowntime> Downtimes { get; } = [];

        public Task<T> ChangeAsync<T>(Guid lineId, Func<CancellationToken, Task<T>> change, CancellationToken token) => change(token);
        public Task<IReadOnlyList<ScheduleLine>> ListLinesAsync(CancellationToken token)
            => Task.FromResult<IReadOnlyList<ScheduleLine>>([new(LineId, "PRES-01")]);
        public Task<IReadOnlyList<Shift>> ListShiftsAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token)
            => Task.FromResult<IReadOnlyList<Shift>>(Shifts);
        public Task<IReadOnlyList<ShiftTemplate>> ListTemplatesAsync(Guid lineId, CancellationToken token)
            => Task.FromResult<IReadOnlyList<ShiftTemplate>>(Templates);
        public Task<IReadOnlyList<LineDowntime>> ListDowntimesAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token)
            => Task.FromResult<IReadOnlyList<LineDowntime>>(Downtimes);
        public Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken token)
            => Task.FromResult(actorId == Supervisor.Id);
        public Task<Shift?> GetShiftAsync(Guid lineId, Guid id, CancellationToken token)
            => Task.FromResult(Shifts.SingleOrDefault(shift => shift.Id == id));
        public Task<bool> HasOpenOrdersAsync(Guid shiftId, CancellationToken token) => Task.FromResult(HasOpenOrders);
        public Task<bool> HasPlanOverlapAsync(Guid lineId, Guid? excludedShiftId, DateTimeOffset start, DateTimeOffset end, CancellationToken token)
            => Task.FromResult(Shifts.Where(shift => shift.Id != excludedShiftId).Select(shift => shift.Plans.MaxBy(plan => plan.Version))
                .Any(plan => plan is not null && plan.StartsAt < end && plan.EndsAt > start));
        public Task<LineDowntime?> FindDowntimeAsync(Guid lineId, Guid id, CancellationToken token)
            => Task.FromResult(Downtimes.SingleOrDefault(downtime => downtime.Id == id));
        public Task<bool> HasDowntimeOverlapAsync(Guid lineId, DateTimeOffset start, DateTimeOffset? end, CancellationToken token)
            => Task.FromResult(Downtimes.Any(item => (end is null || item.StartedAt < end)
                && (item.EndedAt is null || item.EndedAt > start)));
        public void Add(Shift shift) => Shifts.Add(shift);
        public void Add(ShiftTemplate template) => Templates.Add(template);
        public void Add(LineDowntime downtime) => Downtimes.Add(downtime);
    }
}
