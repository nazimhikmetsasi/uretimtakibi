using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class ProductionService
{
    private async Task<Shift?> ResolveShiftAsync(WorkOrder order, DateTimeOffset producedAt, CancellationToken token)
    {
        var planned = await repository.FindPlannedShiftAsync(order.LineId, producedAt, token);
        if (planned is not null) return planned;

        return await repository.HasPlannedShiftsAsync(order.LineId, token) ? null : order.Shift;
    }

    private async Task<Shift> RequireShiftAsync(WorkOrder order, DateTimeOffset producedAt, CancellationToken token)
        => await ResolveShiftAsync(order, producedAt, token)
            ?? throw new ProductionRuleException(ProductionError.InvalidTime, "Üretim saatini kapsayan bir vardiya planı yok.");

    private async Task<Shift> RequireOpenShiftAsync(WorkOrder order, DateTimeOffset producedAt, CancellationToken token)
    {
        var shift = await RequireShiftAsync(order, producedAt, token);
        if (shift.ClosedAt is not null)
            throw new ProductionRuleException(ProductionError.Closed, "Üretim saatindeki vardiya kapalı.");
        return shift;
    }
}
