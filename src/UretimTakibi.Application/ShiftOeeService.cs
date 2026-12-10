namespace UretimTakibi.Application;

public sealed class ShiftOeeService(IShiftOeeRepository repository, TimeProvider clock)
{
    public async Task<ShiftOeeReport?> GetAsync(Guid lineId, Guid shiftId, CancellationToken token = default)
    {
        var source = await repository.GetAsync(lineId, shiftId, token);
        if (source is null) return null;

        var now = clock.GetUtcNow();
        var plan = ShiftSchedulingService.DescribePlan(source.Plan);
        var entries = source.Production.Select(item =>
        {
            var totals = ProductionReportQuantities.From(item.Report);
            return new OeeProductionEntry(item.Report.WorkOrderId, item.OrderNumber, item.LotCode,
                item.Report.ProducedAt, item.IdealCycleSeconds, totals.Good, totals.Scrap);
        }).ToArray();
        var lots = entries.GroupBy(item => new { item.OrderId, item.OrderNumber, item.LotCode, item.IdealCycleSeconds })
            .Select(group => new OeeLotTotals(group.Key.OrderId, group.Key.OrderNumber, group.Key.LotCode,
                group.Key.IdealCycleSeconds, group.Sum(item => (long)item.Good), group.Sum(item => (long)item.Scrap)))
            .OrderBy(item => item.OrderNumber).ThenBy(item => item.LotCode).ToArray();

        return new(source.Shift, plan, now, ShiftOeeCalculator.Calculate(plan, entries, source.Downtimes, now), lots);
    }
}
