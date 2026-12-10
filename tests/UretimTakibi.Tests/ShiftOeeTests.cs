using UretimTakibi.Application;
using UretimTakibi.Domain;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ShiftOeeTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 10, 5, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddHours(8);

    [Fact]
    public void Hand_calculation_and_quality_scrap_use_unrounded_values()
    {
        var plan = Plan(Start, End, [new(240, 270)]);
        var downtime = Stop(Start.AddHours(4), Start.AddHours(5).AddMinutes(15));

        var original = ShiftOeeCalculator.Calculate(plan, [Report(10260, 540, 2m)], [downtime], End);
        var adjusted = ShiftOeeCalculator.Calculate(plan, [Report(10257, 543, 2m)], [downtime], End);

        Assert.Equal(27000m, original.PlannedSeconds);
        Assert.Equal(24300m, original.RunSeconds);
        Assert.Equal(0.90m, original.Availability);
        Assert.Equal(21600m / 24300m, original.Performance);
        Assert.Equal(0.95m, original.Quality);
        Assert.Equal(0.76m, original.Oee);
        Assert.Equal(0.7597777777777777777777777778m, adjusted.Oee);
        Assert.Equal(75.98m, decimal.Round(adjusted.Oee!.Value * 100m, 2));
        Assert.Equal(4500m, Assert.Single(original.Downtimes).ShiftSeconds);
        Assert.Equal(2700m, Assert.Single(original.Downtimes).LostSeconds);
    }

    [Fact]
    public void Different_ideal_cycles_use_ideal_time_weighted_quality()
    {
        var plan = Plan(Start, End, []);
        var result = ShiftOeeCalculator.Calculate(plan,
            [Report(90, 10, 2m), Report(10, 30, 5m)], [], End);

        Assert.Equal(400m / 28800m, result.Performance);
        Assert.Equal(230m / 400m, result.Quality);
        Assert.Equal(100m / 140m, result.PieceQuality);
        Assert.Equal(230m / 28800m, result.Oee);
        Assert.Equal(100L, result.Good);
        Assert.Equal(40L, result.Scrap);
    }

    [Fact]
    public void One_stop_crossing_midnight_affects_each_shift_only_in_its_own_production_window()
    {
        var midnight = new DateTimeOffset(2026, 12, 10, 21, 0, 0, TimeSpan.Zero);
        var before = Plan(midnight.AddHours(-8), midnight, []);
        var after = Plan(midnight, midnight.AddHours(8), [new(0, 15)]);
        var downtime = Stop(midnight.AddMinutes(-25), midnight.AddMinutes(40));

        var left = ShiftOeeCalculator.Calculate(before, [], [downtime], midnight.AddHours(8));
        var right = ShiftOeeCalculator.Calculate(after, [], [downtime], midnight.AddHours(8));

        Assert.Equal(1500m, Assert.Single(left.Downtimes).LostSeconds);
        Assert.Equal(2400m, Assert.Single(right.Downtimes).ShiftSeconds);
        Assert.Equal(1500m, Assert.Single(right.Downtimes).LostSeconds);
    }

    [Fact]
    public void Active_shift_counts_elapsed_time_and_revisions_change_planned_duration()
    {
        var plan = Plan(Start, End, [new(100, 140)]);
        var ongoing = Stop(Start.AddMinutes(90), null);
        var asOf = Start.AddMinutes(120);

        var partial = ShiftOeeCalculator.Calculate(plan, [], [ongoing], asOf);
        var revised = ShiftOeeCalculator.Calculate(Plan(Start, End, [new(110, 150)]), [], [ongoing], asOf);

        Assert.Equal(6000m, partial.PlannedSeconds);
        Assert.Equal(5400m, partial.RunSeconds);
        Assert.Equal(600m, Assert.Single(partial.Downtimes).LostSeconds);
        Assert.Equal(6600m, revised.PlannedSeconds);
        Assert.Equal(1200m, Assert.Single(revised.Downtimes).LostSeconds);
        Assert.Null(partial.Quality);
    }

    [Fact]
    public void Undefined_and_inconsistent_results_keep_source_quantities_visible()
    {
        var plan = Plan(Start, End, []);
        var future = ShiftOeeCalculator.Calculate(plan, [], [], Start.AddMinutes(-1));
        Assert.Null(future.Availability);
        Assert.Null(future.Performance);
        Assert.Null(future.Quality);
        Assert.Null(future.Oee);

        var missingCycle = ShiftOeeCalculator.Calculate(plan, [Report(12, 3, 0m)], [], End);
        Assert.Equal(12L, missingCycle.Good);
        Assert.Equal(0.8m, missingCycle.PieceQuality);
        Assert.Null(missingCycle.Oee);
        Assert.Contains(ShiftOeeIssue.MissingIdealCycle, missingCycle.Issues);

        var outside = ShiftOeeCalculator.Calculate(plan, [Report(12, 3, 2m) with { ProducedAt = End }], [], End);
        Assert.Null(outside.Oee);
        Assert.Contains(ShiftOeeIssue.ProductionOutsidePlan, outside.Issues);

        var tooFast = ShiftOeeCalculator.Calculate(plan, [Report(16000, 0, 2m)], [], End);
        Assert.True(tooFast.Performance > 1m);
        Assert.Contains(ShiftOeeIssue.IdealTimeExceedsRun, tooFast.Issues);
    }

    private static ShiftPlanDetails Plan(DateTimeOffset start, DateTimeOffset end, IReadOnlyList<BreakMinutes> breaks)
        => new(1, start, end, start, "vardiya", null, breaks);

    private static OeeProductionEntry Report(int good, int scrap, decimal cycle)
        => new(Guid.NewGuid(), "UE-024", "PL-UE-024-001", Start.AddHours(1), cycle, good, scrap);

    private static LineDowntime Stop(DateTimeOffset start, DateTimeOffset? end)
        => new() { Id = Guid.NewGuid(), StartedAt = start, EndedAt = end, Cause = DowntimeCause.Breakdown, RecordedBy = "operator" };
}
