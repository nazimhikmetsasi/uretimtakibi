using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlShiftOeeRepository(ProductionDbContext database) : IShiftOeeRepository
{
    public async Task<ShiftOeeSource?> GetAsync(Guid lineId, Guid shiftId, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        // Read the plan, stops, and quantities from one line state.
        if (!await ProductionLineLock.AcquireAsync(database, lineId, token)) return null;

        var shift = await (from item in database.Set<Shift>().AsNoTracking()
                           join line in database.Set<ProductionLine>() on item.LineId equals (Guid?)line.Id
                           where item.Id == shiftId && line.Id == lineId
                           select new OeeShift(line.Id, line.Code, item.Code, item.ClosedAt))
            .SingleOrDefaultAsync(token);
        if (shift is null) return null;

        var plan = await database.Set<ShiftPlan>().AsNoTracking()
            .Where(item => item.ShiftId == shiftId).OrderByDescending(item => item.Version)
            .FirstOrDefaultAsync(token);
        if (plan is null) return null;

        var stops = await database.Set<LineDowntime>().AsNoTracking()
            .Where(item => item.LineId == lineId && item.StartedAt < plan.EndsAt
                && (item.EndedAt == null || item.EndedAt > plan.StartsAt)).ToListAsync(token);

        var production = await (from report in database.Set<ProductionReport>().AsNoTracking().Include(item => item.Revisions)
                                join order in database.WorkOrders on report.WorkOrderId equals order.Id
                                join lot in database.Set<PartLot>() on report.PartLotId equals lot.Id
                                where report.ShiftId == shiftId && order.LineId == lineId
                                select new ShiftOeeProductionSource(report, order.Number, lot.Code, order.IdealCycleSeconds,
                                    lot.DirectBlockedAt != null, lot.Review != null, lot.Review == null ? null : lot.Review.Decision))
            .ToListAsync(token);

        await transaction.CommitAsync(token);
        return new(shift, plan, stops, production);
    }
}
