using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlReportingSnapshotRepository(ProductionDbContext database) : IReportingSnapshotRepository
{
    public async Task<IReadOnlyList<ReportingTarget>> ListTargetsAsync(CancellationToken token)
        => await database.Set<Shift>().AsNoTracking().Where(shift => shift.LineId.HasValue && shift.Plans.Any())
            .OrderBy(shift => shift.LineId).ThenBy(shift => shift.Id)
            .Select(shift => new ReportingTarget(shift.LineId!.Value, shift.Id)).ToListAsync(token);

    public async Task<bool> ReplaceAsync(IReadOnlyList<ReportingShift> shifts, DateTimeOffset startedAt, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        // Publish all three datasets together and prevent an older refresh from overwriting a newer one.
        await database.Database.ExecuteSqlRawAsync(
            """
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock @Resource = N'UretimTakibi.ReportingRefresh',
                @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 15000;
            IF @lockResult < 0 THROW 51001, 'Reporting publication lock unavailable.', 1;
            """, token);

        var snapshots = database.Set<ReportingShift>();
        if (await snapshots.AnyAsync(item => item.RefreshStartedAt > startedAt, token)) return false;

        await database.Set<ReportingLotQuality>().ExecuteDeleteAsync(token);
        await database.Set<ReportingDowntime>().ExecuteDeleteAsync(token);
        await snapshots.ExecuteDeleteAsync(token);
        snapshots.AddRange(shifts);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }
}
