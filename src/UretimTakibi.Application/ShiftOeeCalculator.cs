using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public static class ShiftOeeCalculator
{
    public static ShiftOeeMetrics Calculate(ShiftPlanDetails plan, IReadOnlyList<OeeProductionEntry> production,
        IReadOnlyList<LineDowntime> downtimes, DateTimeOffset asOf)
    {
        var start = plan.StartsAt;
        var end = Earlier(plan.EndsAt, asOf);
        var breaks = plan.Breaks.Select(item => (Start: start.AddMinutes(item.FromMinute),
            End: start.AddMinutes(item.ToMinute))).ToArray();
        var planned = ProductionSeconds(start, end, breaks);

        var issues = new List<ShiftOeeIssue>();
        var losses = new List<OeeDowntime>();
        var coveredUntil = start;
        var hasOverlaps = false;
        foreach (var downtime in downtimes.OrderBy(item => item.StartedAt).ThenBy(item => item.Id))
        {
            var from = Later(start, downtime.StartedAt);
            var to = Earlier(end, downtime.EndedAt ?? asOf);
            if (from >= to) continue;

            hasOverlaps |= from < coveredUntil;
            var loss = ProductionSeconds(Later(from, coveredUntil), to, breaks);
            losses.Add(new(downtime.Cause, downtime.Detail, from, to, Seconds(from, to), loss, downtime.EndedAt is null));
            coveredUntil = Later(coveredUntil, to);
        }

        if (hasOverlaps) issues.Add(ShiftOeeIssue.OverlappingDowntimes);
        var lost = losses.Sum(item => item.LostSeconds);
        var run = planned - lost;
        var good = production.Sum(item => (long)item.Good);
        var scrap = production.Sum(item => (long)item.Scrap);
        var missingCycle = production.Any(item => item.IdealCycleSeconds <= 0);
        var outsidePlan = production.Any(item => item.ProducedAt < start || item.ProducedAt >= plan.EndsAt || item.ProducedAt > asOf);
        if (missingCycle) issues.Add(ShiftOeeIssue.MissingIdealCycle);
        if (outsidePlan) issues.Add(ShiftOeeIssue.ProductionOutsidePlan);

        var idealTotal = production.Sum(item => ((long)item.Good + item.Scrap) * item.IdealCycleSeconds);
        var idealGood = production.Sum(item => item.Good * item.IdealCycleSeconds);
        var validTimeComparison = !missingCycle && !outsidePlan;
        if (validTimeComparison && idealTotal > run) issues.Add(ShiftOeeIssue.IdealTimeExceedsRun);

        return new(planned, run, lost, good, scrap, Ratio(run, planned),
            validTimeComparison ? Ratio(idealTotal, run) : null,
            missingCycle ? null : Ratio(idealGood, idealTotal), Ratio(good, (decimal)good + scrap),
            validTimeComparison ? Ratio(idealGood, planned) : null, losses, issues);
    }

    private static decimal ProductionSeconds(DateTimeOffset start, DateTimeOffset end,
        IReadOnlyList<(DateTimeOffset Start, DateTimeOffset End)> breaks)
        => Seconds(start, end) - breaks.Sum(item => Seconds(Later(start, item.Start), Earlier(end, item.End)));

    private static decimal Seconds(DateTimeOffset start, DateTimeOffset end)
        => end <= start ? 0 : (decimal)(end - start).Ticks / TimeSpan.TicksPerSecond;

    private static DateTimeOffset Later(DateTimeOffset left, DateTimeOffset right) => left > right ? left : right;
    private static DateTimeOffset Earlier(DateTimeOffset left, DateTimeOffset right) => left < right ? left : right;
    private static decimal? Ratio(decimal numerator, decimal denominator) => denominator <= 0 ? null : numerator / denominator;
}
