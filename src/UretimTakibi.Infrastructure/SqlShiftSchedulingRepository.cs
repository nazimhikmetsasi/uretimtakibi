using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlShiftSchedulingRepository(ProductionDbContext database) : IShiftSchedulingRepository
{
    public async Task<T> ChangeAsync<T>(Guid lineId, Func<CancellationToken, Task<T>> change, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        // One line lock covers both the overlap check and the write, even for the first record.
        var locked = await database.Database.SqlQuery<Guid>(
            $"""SELECT [Id] AS [Value] FROM [dbo].[ProductionLine] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {lineId}""")
            .AnyAsync(token);
        if (!locked) throw new ProductionRuleException(ProductionError.NotFound, "Üretim hattı bulunamadı.");

        var result = await change(token);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return result;
    }

    public async Task<IReadOnlyList<ScheduleLine>> ListLinesAsync(CancellationToken token)
        => await database.Set<ProductionLine>().AsNoTracking().OrderBy(item => item.Code)
            .Select(item => new ScheduleLine(item.Id, item.Code)).ToListAsync(token);

    public async Task<IReadOnlyList<Shift>> ListShiftsAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token)
        => await ShiftQuery(lineId).AsNoTrackingWithIdentityResolution()
            .Where(shift => !shift.Plans.Any() || shift.Plans.Any(plan => plan.StartsAt < to && plan.EndsAt > from
                && !shift.Plans.Any(later => later.Version > plan.Version))).ToListAsync(token);

    public async Task<IReadOnlyList<ShiftTemplate>> ListTemplatesAsync(Guid lineId, CancellationToken token)
        => await database.Set<ShiftTemplate>().AsNoTracking().Where(item => item.LineId == lineId)
            .OrderBy(item => item.StartsAtLocal).ThenBy(item => item.Name).ToListAsync(token);

    public async Task<IReadOnlyList<LineDowntime>> ListDowntimesAsync(Guid lineId, DateTimeOffset from, DateTimeOffset to, CancellationToken token)
        => await database.Set<LineDowntime>().AsNoTracking().Where(item => item.LineId == lineId &&
                (item.EndedAt == null || (item.StartedAt < to && item.EndedAt > from)))
            .OrderBy(item => item.EndedAt != null).ThenByDescending(item => item.StartedAt).ToListAsync(token);

    public Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken token)
        => database.Set<Shift>().AnyAsync(shift => shift.LineId == lineId
            && shift.Supervisors.Any(assignment => assignment.UserId == actorId), token);

    public Task<Shift?> GetShiftAsync(Guid lineId, Guid id, CancellationToken token)
        => ShiftQuery(lineId).SingleOrDefaultAsync(item => item.Id == id, token);

    public Task<bool> HasOpenOrdersAsync(Guid shiftId, CancellationToken token)
        => database.WorkOrders.AnyAsync(order => order.ShiftId == shiftId && order.ClosedAt == null, token);

    public Task<bool> HasPlanOverlapAsync(Guid lineId, Guid? excludedShiftId, DateTimeOffset start, DateTimeOffset end, CancellationToken token)
        => database.Set<Shift>().AnyAsync(shift => shift.LineId == lineId && shift.Id != excludedShiftId
            && shift.Plans.Any(plan => plan.StartsAt < end && plan.EndsAt > start
                && !shift.Plans.Any(later => later.Version > plan.Version)), token);

    public Task<LineDowntime?> FindDowntimeAsync(Guid lineId, Guid id, CancellationToken token)
        => database.Set<LineDowntime>().SingleOrDefaultAsync(item => item.LineId == lineId && item.Id == id, token);

    public Task<bool> HasDowntimeOverlapAsync(Guid lineId, DateTimeOffset start, DateTimeOffset? end, CancellationToken token)
        => database.Set<LineDowntime>().AnyAsync(item => item.LineId == lineId
            && (end == null || item.StartedAt < end) && (item.EndedAt == null || item.EndedAt > start), token);

    public void Add(Shift shift) => database.Add(shift);
    public void Add(ShiftTemplate template) => database.Add(template);
    public void Add(LineDowntime downtime) => database.Add(downtime);

    private IQueryable<Shift> ShiftQuery(Guid lineId) => database.Set<Shift>().Where(item => item.LineId == lineId)
        .Include(item => item.Supervisors).Include(item => item.Plans).AsSplitQuery();
}
