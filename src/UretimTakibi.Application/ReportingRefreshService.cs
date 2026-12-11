using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record ReportingTarget(Guid LineId, Guid ShiftId);
public sealed record ReportingRefreshResult(bool Published, int ShiftCount);

public interface IReportingSnapshotRepository
{
    Task<IReadOnlyList<ReportingTarget>> ListTargetsAsync(CancellationToken token);
    Task<bool> ReplaceAsync(IReadOnlyList<ReportingShift> shifts, DateTimeOffset startedAt, CancellationToken token);
}

public sealed class ReportingRefreshService(IReportingSnapshotRepository repository, ShiftOeeService oee, TimeProvider clock)
{
    public async Task<ReportingRefreshResult> RefreshAsync(CancellationToken token)
    {
        var startedAt = clock.GetUtcNow();
        var targets = await repository.ListTargetsAsync(token);
        var shifts = new List<ReportingShift>(targets.Count);
        foreach (var target in targets)
        {
            var report = await oee.GetAsync(target.LineId, target.ShiftId, token);
            if (report is not null) shifts.Add(Describe(target, report, startedAt));
        }

        return new(await repository.ReplaceAsync(shifts, startedAt, token), shifts.Count);
    }

    private static ReportingShift Describe(ReportingTarget target, ShiftOeeReport report, DateTimeOffset startedAt)
    {
        var metrics = report.Metrics;
        var shift = new ReportingShift
        {
            ShiftId = target.ShiftId,
            LineId = target.LineId,
            LineCode = report.Shift.LineCode,
            ShiftCode = report.Shift.ShiftCode,
            ShiftDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(report.Plan.StartsAt, ShiftSchedulingService.TimeZone).DateTime),
            PlanVersion = report.Plan.Version,
            StartsAt = report.Plan.StartsAt,
            EndsAt = report.Plan.EndsAt,
            ClosedAt = report.Shift.ClosedAt,
            CalculatedAt = report.AsOf,
            RefreshStartedAt = startedAt,
            PlannedSeconds = metrics.PlannedSeconds,
            RunSeconds = metrics.RunSeconds,
            DowntimeSeconds = metrics.DowntimeSeconds,
            GoodQuantity = metrics.Good,
            ScrapQuantity = metrics.Scrap,
            Availability = metrics.Availability,
            Performance = metrics.Performance,
            Quality = metrics.Quality,
            PieceQuality = metrics.PieceQuality,
            Oee = metrics.Oee,
            HasIssues = metrics.Issues.Count > 0
        };

        shift.Downtimes.AddRange(metrics.Downtimes.GroupBy(item => item.Cause).Select(group => new ReportingDowntime
        {
            ShiftId = shift.ShiftId,
            Cause = group.Key,
            StopCount = group.Count(),
            ShiftSeconds = group.Sum(item => item.ShiftSeconds),
            LostSeconds = group.Sum(item => item.LostSeconds)
        }));
        shift.Lots.AddRange(report.Lots.Select(lot => new ReportingLotQuality
        {
            ShiftId = shift.ShiftId,
            OrderNumber = lot.OrderNumber,
            LotCode = lot.LotCode,
            State = lot.QualityState,
            GoodQuantity = lot.Good,
            ScrapQuantity = lot.Scrap
        }));
        return shift;
    }
}
