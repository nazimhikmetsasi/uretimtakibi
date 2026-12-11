using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlErpDispatchRepository(ProductionDbContext database) : IErpDispatchRepository
{
    public async Task<IReadOnlyList<ErpPendingDelivery>> GetDueAsync(DateTimeOffset now, int limit, CancellationToken token)
        => await database.Set<ErpProductionMessage>().AsNoTracking()
            .Where(item => item.SentAt == null && (item.NextAttemptAt == null || item.NextAttemptAt <= now))
            .OrderBy(item => item.NextAttemptAt ?? item.QueuedAt)
            .ThenBy(item => item.ReportId).ThenBy(item => item.Version).Take(limit)
            .Select(item => new ErpPendingDelivery(new ErpProductionResult(item.ReportId, item.Version,
                item.ExternalOrderNumber, item.PartLotCode, item.MaterialLotCode, item.ShiftCode, item.ProducedAt,
                item.GoodQuantity, item.ScrapQuantity), item.FailedAttempts))
            .ToListAsync(token);

    public async Task<bool> TryClaimAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset now,
        DateTimeOffset expiry, CancellationToken token)
        => await Unsent(snapshot).Where(item => item.NextAttemptAt == null || item.NextAttemptAt <= now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.LeaseId, leaseId)
                .SetProperty(item => item.NextAttemptAt, expiry), token) == 1;

    public Task CompleteAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset sentAt, CancellationToken token)
        => Unsent(snapshot).Where(item => item.LeaseId == leaseId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.SentAt, sentAt)
                .SetProperty(item => item.LeaseId, (Guid?)null).SetProperty(item => item.NextAttemptAt, (DateTimeOffset?)null)
                .SetProperty(item => item.LastFailure, (string?)null), token);

    public Task RetryAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset retryAt, string failure, CancellationToken token)
        => Unsent(snapshot).Where(item => item.LeaseId == leaseId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.FailedAttempts, item => item.FailedAttempts + 1)
                .SetProperty(item => item.NextAttemptAt, retryAt).SetProperty(item => item.LeaseId, (Guid?)null)
                .SetProperty(item => item.LastFailure, failure), token);

    private IQueryable<ErpProductionMessage> Unsent(ErpProductionResult snapshot)
        => database.Set<ErpProductionMessage>().Where(item => item.ReportId == snapshot.ReportId
            && item.Version == snapshot.Version && item.SentAt == null);
}
