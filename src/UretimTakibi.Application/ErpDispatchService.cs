namespace UretimTakibi.Application;

public sealed record ErpPendingDelivery(ErpProductionResult Snapshot, int FailedAttempts);

public interface IErpProductionTransport
{
    Task<string?> SendAsync(ErpProductionResult snapshot, CancellationToken token);
}

public interface IErpDispatchRepository
{
    Task<IReadOnlyList<ErpPendingDelivery>> GetDueAsync(DateTimeOffset now, int limit, CancellationToken token);
    Task<bool> TryClaimAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset now, DateTimeOffset expiry, CancellationToken token);
    Task CompleteAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset sentAt, CancellationToken token);
    Task RetryAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset retryAt, string failure, CancellationToken token);
}

public sealed class ErpDispatchService(IErpDispatchRepository repository, IErpProductionTransport transport, TimeProvider clock)
{
    public const int FailureMessageLimit = 160;
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private const int BatchSize = 20;

    public async Task DispatchAsync(CancellationToken token)
    {
        var batch = await repository.GetDueAsync(clock.GetUtcNow(), BatchSize, token);
        foreach (var item in batch)
        {
            var snapshot = item.Snapshot;
            var leaseId = Guid.NewGuid();
            var start = clock.GetUtcNow();
            if (!await repository.TryClaimAsync(snapshot, leaseId, start, start + LeaseDuration, token)) continue;

            var failure = await transport.SendAsync(snapshot, token);
            var finished = clock.GetUtcNow();
            if (failure is null)
            {
                await repository.CompleteAsync(snapshot, leaseId, finished, token);
            }
            else
            {
                var delay = TimeSpan.FromSeconds(Math.Min(300, 5 * (1 << Math.Min(6, item.FailedAttempts))));
                await repository.RetryAsync(snapshot, leaseId, finished + delay, failure, token);
            }
        }
    }
}
