using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed record ProductionActor(string Id, bool IsOperator, bool IsSupervisor);
public sealed record CorrectProduction(Guid OrderId, Guid ReportId, int ExpectedVersion, Guid RequestId,
    int Good, int Scrap, string Reason, ProductionActor Actor);
public sealed record RecordMissingProduction(Guid OrderId, Guid PartLotId, Guid RequestId,
    int Good, int Scrap, DateTimeOffset ProducedAt, string Reason, ProductionActor Actor);
public sealed record CloseWorkOrder(Guid OrderId, int ExpectedActivityVersion, ProductionActor Actor)
{
    public decimal? LaborCost { get; init; }
}

public sealed partial class ProductionService
{
    public const int MaxReasonLength = 256;

    public Task<ReportDetails> CorrectAsync(CorrectProduction command, CancellationToken token = default)
    {
        EnsureRequest(command.RequestId, command.Actor.Id);
        EnsureQuantities(command.Good, command.Scrap);
        var reason = RequireReason(command.Reason);
        return repository.ChangeAsync(command.OrderId, (order, _) =>
        {
            var (reportLot, report) = FindReport(order, command.ReportId);
            var replay = report.Revisions.SingleOrDefault(revision => revision.RequestId == command.RequestId);
            if (replay is not null)
            {
                if (replay.AdditionalQualityScrap != 0 || replay.ChangedBy != command.Actor.Id || replay.Good != command.Good || replay.Scrap != command.Scrap
                    || replay.Reason != reason || replay.Version - 1 != command.ExpectedVersion)
                    throw Conflict("Bu düzeltme isteği daha önce farklı bilgilerle kaydedildi.");
                return Task.FromResult(Details(report));
            }

            EnsureCanAdjust(order, reportLot, report.Shift, command.Actor, report.RecordedBy);
            var current = Details(report);
            if (command.ExpectedVersion != current.Version)
                throw Conflict("Bildirim başka bir işlemle değişti. Güncel adetleri kontrol et.");
            if (command.Good < current.QualityScrap || command.Scrap > int.MaxValue - current.QualityScrap)
                throw new ProductionRuleException(ProductionError.InvalidQuantity, "Düzeltilen adetler kesinleşen kalite ıskartasını karşılamalı ve adet sınırını aşmamalı.");
            if (current.ReportedGood == command.Good && current.ReportedScrap == command.Scrap)
                throw Conflict("Düzeltme için adetlerden en az birini değiştir.");

            var changedAt = clock.GetUtcNow();
            report.Revisions.Add(new ProductionRevision
            {
                Id = Guid.NewGuid(),
                ReportId = report.Id,
                RequestId = command.RequestId,
                Version = current.Version + 1,
                PreviousGood = current.ReportedGood,
                PreviousScrap = current.ReportedScrap,
                Good = command.Good,
                Scrap = command.Scrap,
                Reason = reason,
                ChangedAt = changedAt,
                ChangedBy = command.Actor.Id
            });
            return Task.FromResult(CompleteReportChange(order, reportLot, report, changedAt));
        }, token);
    }

    public Task<ReportDetails> RecordMissingAsync(RecordMissingProduction command, CancellationToken token = default)
    {
        EnsureRequest(command.RequestId, command.Actor.Id);
        EnsureQuantities(command.Good, command.Scrap);
        var reason = RequireReason(command.Reason);
        var reportCommand = new RecordProduction(command.OrderId, command.PartLotId, command.RequestId,
            command.Good, command.Scrap, command.Actor.Id);
        return repository.ChangeAsync(command.OrderId, async (order, cancellationToken) =>
        {
            var replay = ReplayedReport(order, reportCommand, command.ProducedAt, reason);
            if (replay is not null) return Details(replay);

            var lot = FindLot(order, command.PartLotId);

            var now = clock.GetUtcNow();
            var producedAt = command.ProducedAt.ToUniversalTime();
            if (producedAt < lot.OpenedAt || producedAt > now
                || lot.ClosedAt is { } lotEnd && producedAt > lotEnd
                || order.ClosedAt is { } orderEnd && producedAt > orderEnd)
                throw new ProductionRuleException(ProductionError.InvalidTime, "Üretim zamanı lot ve iş emrinin açık olduğu aralıkta olmalı.");

            var shift = await RequireShiftAsync(order, producedAt, cancellationToken);
            if (shift.ClosedAt is { } shiftEnd && producedAt > shiftEnd)
                throw new ProductionRuleException(ProductionError.InvalidTime, "Üretim zamanı vardiyanın kapanışından sonra olamaz.");
            EnsureCanAdjust(order, lot, shift, command.Actor);

            var material = await GetSourceMaterialAsync(lot, cancellationToken);
            if (material.BlockedAt is { } blockedAt)
            {
                if (producedAt >= blockedAt)
                    throw new ProductionRuleException(ProductionError.BlockedMaterial, "Bu üretim zamanı sac lotunun blokajından önce olmalı.");

                lot.Review ??= await repository.GetReviewAsync(lot.Id, cancellationToken);
                QualityService.QueueReview(lot, now);
            }

            EnsurePartLotAvailable(lot, producedAt);
            return AddReport(order, lot, shift, reportCommand, producedAt, now, reason);
        }, token);
    }

    public Task<OrderSummary> CloseAsync(CloseWorkOrder command, CancellationToken token = default)
        => repository.ChangeAsync(command.OrderId, async (order, ct) =>
        {
            if (!IsAssignedSupervisor(order.Shift, command.Actor))
                throw Forbidden("Yalnızca bu vardiyaya atanmış sorumlu iş emrini kapatabilir.");
            if (order.ClosedAt is not null) return Summary(order);
            if (order.StartedAt is null)
                throw new ProductionRuleException(ProductionError.Closed, "İş emri başlamadan kapatılamaz.");
            if (order.ActivityVersion != command.ExpectedActivityVersion)
                throw Conflict("İş emri değişti. Kapatmadan önce güncel lotları ve adetleri kontrol et.");

            var now = clock.GetUtcNow();
            if (order.Inventory is { } inventory)
            {
                if (command.LaborCost is not { } labor || labor < 0 || labor >= 10_000_000_000_000_000m
                    || labor != decimal.Round(labor, 2))
                    throw new ProductionRuleException(ProductionError.InvalidQuantity, "Geçerli bir işçilik tutarı girin. İşçilik yoksa 0 girin.");

                await PostInventoryAsync(order, inventory, labor, command.Actor.Id, now, ct);
            }
            var active = order.PartLots.SingleOrDefault(lot => lot.ClosedAt is null);
            if (active is not null) active.ClosedAt = now;
            order.ClosedAt = now;
            order.ClosedBy = command.Actor.Id;
            order.ActivityVersion++;
            return Summary(order);
        }, token);

    internal static string RequireReason(string input)
    {
        var reason = input.Trim();
        if (reason.Length is 0 or > MaxReasonLength)
            throw new ProductionRuleException(ProductionError.InvalidReason, $"Gerekçe 1–{MaxReasonLength} karakter olmalı.");
        return reason;
    }

    private static bool IsAssignedSupervisor(Shift shift, ProductionActor actor)
        => actor.IsSupervisor && shift.Supervisors.Any(item => item.UserId == actor.Id);

    private static bool CanAdjust(WorkOrder order, PartLot lot, Shift shift, ProductionActor actor, string? reportOwner = null)
        => order.ClosedAt is null && lot.ClosedAt is null && shift.ClosedAt is null
            ? actor.IsOperator && (reportOwner is null || reportOwner == actor.Id)
            : IsAssignedSupervisor(shift, actor);

    private static void EnsureCanAdjust(WorkOrder order, PartLot lot, Shift shift, ProductionActor actor, string? reportOwner = null)
    {
        if (!CanAdjust(order, lot, shift, actor, reportOwner))
            throw Forbidden("Açık kayıtta operatör, kapanıştan sonra atanmış vardiya sorumlusu işlem yapabilir.");
    }

    private static ProductionRuleException Forbidden(string message) => new(ProductionError.Forbidden, message);
}
