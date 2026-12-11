using UretimTakibi.Application;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class ErpDeliveryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Start = new(2026, 12, 11, 6, 0, 0, TimeSpan.Zero);
    private static readonly ErpProductionResult Snapshot = new(Guid.NewGuid(), 1, "SAT-1001", "PL-ERP-SAT-1001-001",
        "SAC-012", "VARDIYA-01", Start.AddHours(-1), 95, 5);

    [Fact]
    public async Task Timeout_keeps_the_same_snapshot_pending_and_retries_to_success()
    {
        var clock = new MutableClock(Start);
        var store = new DispatchStore();
        var transport = new ReceiptTransport();
        var service = new ErpDispatchService(store, transport, clock);

        await service.DispatchAsync(Token);
        Assert.Null(store.SentAt);
        Assert.Equal(Start.AddSeconds(5), store.NextAttemptAt);
        Assert.Equal("ERP yanıtı alınamadı.", store.Failure);
        Assert.Single(transport.Requests);
        await service.DispatchAsync(Token);
        Assert.Single(transport.Requests);
        clock.Now = Start.AddSeconds(5);
        await service.DispatchAsync(Token);
        Assert.Equal(clock.Now, store.SentAt);
        Assert.Equal([Snapshot, Snapshot], transport.Requests);
    }

    [Fact]
    public async Task An_unavailable_lease_never_sends_the_message()
    {
        var store = new DispatchStore { NextAttemptAt = Start.AddSeconds(30) };
        var transport = new ReceiptTransport();
        var service = new ErpDispatchService(store, transport, new MutableClock(Start));

        await service.DispatchAsync(Token);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Receiver_is_idempotent_and_rejects_changes_to_a_version_or_report_identity()
    {
        var store = new ReceiptStore();
        var service = new ErpReceiptService(store);

        Assert.Equal(ErpReceiptOutcome.Applied, await service.ReceiveAsync(Snapshot, Token));
        Assert.Equal(ErpReceiptOutcome.Repeated, await service.ReceiveAsync(Snapshot, Token));
        Assert.Equal(ErpReceiptOutcome.Conflict, await service.ReceiveAsync(Snapshot with { GoodQuantity = 99 }, Token));
        Assert.Equal(ErpReceiptOutcome.Stale, await service.ReceiveAsync(Snapshot with { Version = 0, GoodQuantity = 98, ScrapQuantity = 2 }, Token));
        Assert.Equal(ErpReceiptOutcome.Conflict, await service.ReceiveAsync(Snapshot with { Version = 2, ShiftCode = "GECE" }, Token));
        Assert.Equal(ErpReceiptOutcome.Invalid, await service.ReceiveAsync(Snapshot with { GoodQuantity = -1 }, Token));
        Assert.Equal(Snapshot, store.Snapshots.MaxBy(item => item.Version));
    }

    private sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class DispatchStore : IErpDispatchRepository
    {
        public DateTimeOffset? NextAttemptAt { get; set; }
        public DateTimeOffset? SentAt { get; private set; }
        public string? Failure { get; private set; }
        private Guid? lease;
        private int failedAttempts;

        public Task<IReadOnlyList<ErpPendingDelivery>> GetDueAsync(DateTimeOffset now, int limit, CancellationToken token)
            => Task.FromResult<IReadOnlyList<ErpPendingDelivery>>(SentAt is null
                ? [new(Snapshot, failedAttempts)] : []);

        public Task<bool> TryClaimAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset now, DateTimeOffset expiry, CancellationToken token)
        {
            if (SentAt is not null || NextAttemptAt > now) return Task.FromResult(false);
            lease = leaseId;
            NextAttemptAt = expiry;
            return Task.FromResult(true);
        }

        public Task CompleteAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset sentAt, CancellationToken token)
        {
            Assert.Equal(lease, leaseId);
            SentAt = sentAt;
            return Task.CompletedTask;
        }

        public Task RetryAsync(ErpProductionResult snapshot, Guid leaseId, DateTimeOffset retryAt, string failure, CancellationToken token)
        {
            Assert.Equal(lease, leaseId);
            NextAttemptAt = retryAt;
            Failure = failure;
            failedAttempts++;
            return Task.CompletedTask;
        }
    }

    private sealed class ReceiptTransport : IErpProductionTransport
    {
        public List<ErpProductionResult> Requests { get; } = [];
        public Task<string?> SendAsync(ErpProductionResult snapshot, CancellationToken token)
        {
            Requests.Add(snapshot);
            return Task.FromResult(Requests.Count == 1 ? "ERP yanıtı alınamadı." : null);
        }
    }

    private sealed class ReceiptStore : IErpReceiptRepository
    {
        public List<ErpProductionResult> Snapshots { get; } = [];
        public Task<ErpReceiptOutcome> ReceiveAsync(ErpProductionResult snapshot,
            Func<ErpProductionResult?, ErpProductionResult?, ErpReceiptOutcome> decide, CancellationToken token)
        {
            var latest = Snapshots.MaxBy(item => item.Version);
            var sameVersion = Snapshots.SingleOrDefault(item => item.Version == snapshot.Version);
            var outcome = decide(latest, sameVersion);
            if (outcome is ErpReceiptOutcome.Applied or ErpReceiptOutcome.Stale) Snapshots.Add(snapshot);
            return Task.FromResult(outcome);
        }
    }
}
