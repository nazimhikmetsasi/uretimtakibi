using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record BlockPartLot(Guid OrderId, Guid PartLotId, string Reason, string Actor);
public sealed record ConfirmQualityScrap(Guid OrderId, Guid ReportId, int ExpectedVersion, Guid RequestId,
    int Quantity, string Reason, string Actor);
public sealed record PartLotBlockDetails(DateTimeOffset BlockedAt, string Reason, string BlockedBy);

public sealed partial class ProductionService
{
    public Task<LotDetails> BlockPartLotAsync(BlockPartLot command, CancellationToken token = default)
    {
        var reason = RequireReason(command.Reason);
        EnsureQualityActor(command.Actor);
        return repository.ChangeAsync(command.OrderId, (order, _) =>
        {
            var lot = FindLot(order, command.PartLotId);
            if (lot.DirectBlockedAt is not null)
            {
                if (lot.DirectBlockedBy != command.Actor || lot.DirectBlockReason != reason)
                    throw Conflict("Parça lotu daha önce başka bir kararla bloke edilmiş.");
                return Task.FromResult(Details(lot));
            }
            if (lot.Review?.Decision == QualityDisposition.Quarantined)
                throw Conflict("Parça lotu zaten karantinada.");

            lot.DirectBlockedAt = clock.GetUtcNow();
            lot.DirectBlockedBy = command.Actor;
            lot.DirectBlockReason = reason;
            order.ActivityVersion++;
            return Task.FromResult(Details(lot));
        }, token);
    }

    public Task<ReportDetails> ConfirmQualityScrapAsync(ConfirmQualityScrap command, CancellationToken token = default)
    {
        EnsureRequest(command.RequestId, command.Actor);
        var reason = RequireReason(command.Reason);
        if (command.Quantity <= 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Kesin ıskarta adedi pozitif olmalı.");

        return repository.ChangeAsync(command.OrderId, (order, _) =>
        {
            var (lot, report) = FindReport(order, command.ReportId);
            var replay = report.Revisions.SingleOrDefault(revision => revision.RequestId == command.RequestId);
            if (replay is not null)
            {
                if (replay.AdditionalQualityScrap != command.Quantity || replay.ChangedBy != command.Actor
                    || replay.Reason != reason || replay.Version - 1 != command.ExpectedVersion)
                    throw Conflict("Bu ıskarta isteği daha önce farklı bilgilerle kaydedildi.");
                return Task.FromResult(Details(report));
            }

            if (!IsQuarantined(lot))
                throw Conflict("Kesin ıskarta kaydı için parça lotu karantinada olmalı.");

            var current = Details(report);
            if (command.ExpectedVersion != current.Version)
                throw Conflict("Bildirim başka bir işlemle değişti. Güncel adetleri kontrol et.");
            if (command.Quantity > current.Good || command.Quantity > int.MaxValue - current.Scrap)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Iskarta adedi mevcut sağlam adede veya adet sınırına uygun olmalı.");

            var changedAt = clock.GetUtcNow();
            report.Revisions.Add(new ProductionRevision
            {
                Id = Guid.NewGuid(),
                ReportId = report.Id,
                RequestId = command.RequestId,
                Version = current.Version + 1,
                PreviousGood = current.Good,
                PreviousScrap = current.Scrap,
                Good = current.Good - command.Quantity,
                Scrap = current.Scrap + command.Quantity,
                AdditionalQualityScrap = command.Quantity,
                Reason = reason,
                ChangedAt = changedAt,
                ChangedBy = command.Actor
            });
            return Task.FromResult(CompleteReportChange(order, lot, report, changedAt));
        }, token);
    }

    internal static bool IsHeldForQuality(PartLot lot) =>
        IsQuarantined(lot) || lot.MaterialLot.BlockedAt is not null && lot.Review?.Decision != QualityDisposition.Cleared;

    private static bool IsQuarantined(PartLot lot)
        => lot.DirectBlockedAt is not null || lot.Review?.Decision == QualityDisposition.Quarantined;

    private static void EnsurePartLotAvailable(PartLot lot, DateTimeOffset? producedAt = null)
    {
        var reviewBlock = lot.Review?.Decision == QualityDisposition.Quarantined ? lot.Review.DecidedAt : null;
        if (lot.DirectBlockedAt is { } blockedAt && (producedAt is null || producedAt >= blockedAt)
            || reviewBlock is { } quarantinedAt && (producedAt is null || producedAt >= quarantinedAt))
            throw new ProductionRuleException(ProductionError.BlockedPartLot, "Parça lotu karantinada. Yeni üretim için başka bir parça lotu aç.");
    }

    private static (PartLot Lot, ProductionReport Report) FindReport(WorkOrder order, Guid reportId)
    {
        foreach (var lot in order.PartLots)
        {
            var report = lot.Reports.SingleOrDefault(item => item.Id == reportId);
            if (report is not null) return (lot, report);
        }
        throw new ProductionRuleException(ProductionError.NotFound, "Üretim bildirimi bulunamadı.");
    }

    private static void EnsureQualityActor(string actor)
    {
        if (string.IsNullOrWhiteSpace(actor))
            throw Forbidden("Kalite işlemi için geçerli bir kullanıcı gerekli.");
    }
}
