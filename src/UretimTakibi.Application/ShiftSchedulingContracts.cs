using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record ScheduleLine(Guid Id, string Code);
public sealed record BreakMinutes(int FromMinute, int ToMinute);
public sealed record TemplateDetails(Guid Id, string Name, TimeOnly StartsAtLocal, int DurationMinutes,
    IReadOnlyList<BreakMinutes> Breaks);
public sealed record ShiftPlanDetails(int Version, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    DateTimeOffset ChangedAt, string ChangedBy, string? Reason, IReadOnlyList<BreakMinutes> Breaks);
public sealed record ScheduledShift(Guid Id, string Code, DateTimeOffset? ClosedAt, bool CanManage,
    IReadOnlyList<ShiftPlanDetails> Plans);
public sealed record DowntimeDetails(Guid Id, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, TimeSpan Duration,
    DowntimeCause Cause, string? Detail, string? EntryReason);
public sealed record ShiftSchedule(ScheduleLine? Line, IReadOnlyList<ScheduleLine> Lines, DateOnly Date, bool CanPlan,
    DateTimeOffset AsOf, IReadOnlyList<TemplateDetails> Templates, IReadOnlyList<ScheduledShift> Shifts,
    IReadOnlyList<DowntimeDetails> Downtimes);

public interface IShiftSchedulingRepository
{
    Task<T> ChangeAsync<T>(Guid lineId, Func<CancellationToken, Task<T>> change, CancellationToken token);
    Task<IReadOnlyList<ScheduleLine>> ListLinesAsync(CancellationToken token);
    Task<IReadOnlyList<Shift>> ListShiftsAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token);
    Task<IReadOnlyList<ShiftTemplate>> ListTemplatesAsync(Guid lineId, CancellationToken token);
    Task<IReadOnlyList<LineDowntime>> ListDowntimesAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token);
    Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken token);
    Task<Shift?> GetShiftAsync(Guid lineId, Guid id, CancellationToken token);
    Task<bool> HasOpenOrdersAsync(Guid shiftId, CancellationToken token);
    Task<bool> HasPlanOverlapAsync(Guid lineId, Guid? excludedShiftId, DateTimeOffset start, DateTimeOffset end, CancellationToken token);
    Task<LineDowntime?> FindDowntimeAsync(Guid lineId, Guid id, CancellationToken token);
    Task<bool> HasDowntimeOverlapAsync(Guid lineId, DateTimeOffset start, DateTimeOffset? end, CancellationToken token);
    void Add(Shift shift);
    void Add(ShiftTemplate template);
    void Add(LineDowntime downtime);
}
