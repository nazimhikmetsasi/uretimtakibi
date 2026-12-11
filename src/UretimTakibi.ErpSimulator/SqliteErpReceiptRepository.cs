using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;

namespace UretimTakibi.ErpSimulator;

internal sealed class SqliteErpReceiptRepository(ErpSimulatorDbContext database) : IErpReceiptRepository
{
    public async Task<ErpReceiptOutcome> ReceiveAsync(ErpProductionResult snapshot,
        Func<ErpProductionResult?, ErpProductionResult?, ErpReceiptOutcome> decide, CancellationToken token)
    {
        await database.Database.OpenConnectionAsync(token);
        var connection = (SqliteConnection)database.Database.GetDbConnection();
        // Acquire the SQLite write lock before looking up versions, including first deliveries.
        await using var transaction = connection.BeginTransaction(deferred: false);
        await using var enlisted = await database.Database.UseTransactionAsync(transaction, token);
        var latest = await LatestAsync(snapshot.ReportId, token);
        var sameVersion = latest?.Version == snapshot.Version ? latest : await database.Receipts.AsNoTracking()
            .SingleOrDefaultAsync(item => item.ReportId == snapshot.ReportId && item.Version == snapshot.Version, token);
        var outcome = decide(latest?.Snapshot(), sameVersion?.Snapshot());

        if (outcome is ErpReceiptOutcome.Applied or ErpReceiptOutcome.Stale)
        {
            database.Receipts.Add(ErpReceiptRow.From(snapshot));
            await database.SaveChangesAsync(token);
        }

        await transaction.CommitAsync(token);
        return outcome;
    }

    public async Task<ErpProductionResult?> GetLatestAsync(Guid reportId, CancellationToken token)
        => (await LatestAsync(reportId, token))?.Snapshot();

    public async Task<ErpOrderResultTotals> GetTotalsAsync(string externalOrderNumber, CancellationToken token)
    {
        var totals = await database.Receipts.AsNoTracking()
            .Where(item => item.ExternalOrderNumber == externalOrderNumber
                && !database.Receipts.Any(later => later.ReportId == item.ReportId && later.Version > item.Version))
            .GroupBy(item => item.ExternalOrderNumber)
            .Select(group => new ErpOrderResultTotals(group.Key, group.Count(),
                group.Sum(item => (long)item.GoodQuantity), group.Sum(item => (long)item.ScrapQuantity)))
            .SingleOrDefaultAsync(token);
        return totals ?? new(externalOrderNumber, 0, 0, 0);
    }

    private Task<ErpReceiptRow?> LatestAsync(Guid reportId, CancellationToken token)
        => database.Receipts.AsNoTracking().Where(item => item.ReportId == reportId)
            .OrderByDescending(item => item.Version).FirstOrDefaultAsync(token);
}
