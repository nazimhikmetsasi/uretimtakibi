using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public enum ShiftOeeIssue { MissingIdealCycle, ProductionOutsidePlan, IdealTimeExceedsRun, OverlappingDowntimes }

public sealed record OeeProductionEntry(Guid OrderId, string OrderNumber, string LotCode, DateTimeOffset ProducedAt,
    decimal IdealCycleSeconds, int Good, int Scrap, LotQualityState QualityState = LotQualityState.NoReview);
public sealed record OeeLotTotals(Guid OrderId, string OrderNumber, string LotCode, decimal IdealCycleSeconds, long Good, long Scrap, LotQualityState QualityState);
public sealed record OeeDowntime(DowntimeCause Cause, string? Detail, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    decimal ShiftSeconds, decimal LostSeconds, bool IsOpen);
public sealed record ShiftOeeMetrics(decimal PlannedSeconds, decimal RunSeconds, decimal DowntimeSeconds,
    long Good, long Scrap, decimal? Availability, decimal? Performance, decimal? Quality, decimal? PieceQuality,
    decimal? Oee, IReadOnlyList<OeeDowntime> Downtimes, IReadOnlyList<ShiftOeeIssue> Issues);

public sealed record OeeShift(Guid LineId, string LineCode, string ShiftCode, DateTimeOffset? ClosedAt);
public sealed record ShiftOeeProductionSource(ProductionReport Report, string OrderNumber, string LotCode, decimal IdealCycleSeconds,
    bool DirectlyBlocked, bool HasReview, QualityDisposition? Decision);
public sealed record ShiftOeeSource(OeeShift Shift, ShiftPlan Plan, IReadOnlyList<LineDowntime> Downtimes,
    IReadOnlyList<ShiftOeeProductionSource> Production);
public sealed record ShiftOeeReport(OeeShift Shift, ShiftPlanDetails Plan, DateTimeOffset AsOf, ShiftOeeMetrics Metrics,
    IReadOnlyList<OeeLotTotals> Lots);

public interface IShiftOeeRepository
{
    Task<ShiftOeeSource?> GetAsync(Guid lineId, Guid shiftId, CancellationToken token);
}
