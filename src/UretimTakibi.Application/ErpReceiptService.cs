namespace UretimTakibi.Application;

public enum ErpReceiptOutcome { Applied, Repeated, Stale, Conflict, Invalid }

public interface IErpReceiptRepository
{
    Task<ErpReceiptOutcome> ReceiveAsync(ErpProductionResult snapshot,
        Func<ErpProductionResult?, ErpProductionResult?, ErpReceiptOutcome> decide, CancellationToken token);
}

public sealed class ErpReceiptService(IErpReceiptRepository repository)
{
    public Task<ErpReceiptOutcome> ReceiveAsync(ErpProductionResult snapshot, CancellationToken token)
    {
        if (snapshot.ReportId == Guid.Empty || snapshot.Version < 0 || snapshot.ProducedAt == default
            || snapshot.GoodQuantity < 0 || snapshot.ScrapQuantity < 0
            || (snapshot.GoodQuantity == 0 && snapshot.ScrapQuantity == 0)
            || !ValidCode(snapshot.ExternalOrderNumber, ErpOrderIntakeService.ExternalOrderLimit)
            || !ValidCode(snapshot.PartLotCode, 48) || !ValidCode(snapshot.MaterialLotCode, 32) || !ValidCode(snapshot.ShiftCode, 32))
            return Task.FromResult(ErpReceiptOutcome.Invalid);

        snapshot = snapshot with { ExternalOrderNumber = snapshot.ExternalOrderNumber.Trim().ToUpperInvariant() };
        return repository.ReceiveAsync(snapshot, (latest, sameVersion) =>
        {
            if (sameVersion is not null)
                return sameVersion == snapshot ? ErpReceiptOutcome.Repeated : ErpReceiptOutcome.Conflict;

            if (latest is null) return ErpReceiptOutcome.Applied;
            if (latest.ExternalOrderNumber != snapshot.ExternalOrderNumber || latest.PartLotCode != snapshot.PartLotCode
                || latest.MaterialLotCode != snapshot.MaterialLotCode || latest.ShiftCode != snapshot.ShiftCode
                || latest.ProducedAt != snapshot.ProducedAt)
                return ErpReceiptOutcome.Conflict;

            return snapshot.Version < latest.Version ? ErpReceiptOutcome.Stale : ErpReceiptOutcome.Applied;
        }, token);
    }

    private static bool ValidCode(string? value, int length)
        => !string.IsNullOrWhiteSpace(value) && value.Length <= length;
}
