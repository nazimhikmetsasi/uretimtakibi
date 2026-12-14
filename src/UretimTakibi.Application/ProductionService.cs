using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class ProductionService(IProductionRepository repository, TimeProvider clock, StockService? inventoryStock = null)
{
    internal static WorkOrder NewWorkOrder(string number, Guid lineId, Guid shiftId, Product product,
        int targetQuantity, string? externalOrderNumber = null, Guid? salesOrderLineId = null) => new()
        {
            Id = Guid.NewGuid(),
            Number = number,
            ExternalOrderNumber = externalOrderNumber,
            SalesOrderLineId = salesOrderLineId,
            RequiresInventoryControl = salesOrderLineId.HasValue,
            LineId = lineId,
            ShiftId = shiftId,
            ProductId = product.Id,
            TargetQuantity = targetQuantity,
            IdealCycleSeconds = product.IdealCycleSeconds
        };

    public async Task<IReadOnlyList<OrderSummary>> ListAsync(CancellationToken cancellationToken = default)
        => (await repository.ListAsync(cancellationToken)).Select(Summary).ToArray();

    public async Task<OrderDetails?> GetAsync(Guid orderId, CancellationToken cancellationToken = default, ProductionActor? actor = null)
    {
        var order = await repository.GetOrderAsync(orderId, cancellationToken);
        if (order is null) return null;

        var materials = await repository.ListMaterialsAsync(cancellationToken);
        var lots = order.PartLots.OrderBy(lot => lot.Sequence).Select(Details).ToArray();
        var active = lots.SingleOrDefault(lot => lot.ClosedAt is null);
        var alternatives = materials.Where(lot => active?.IsQuarantined == true || lot.Code != active?.MaterialCode)
            .Select(lot => new MaterialOption(lot.Id, lot.Code)).ToArray();
        var good = lots.Sum(lot => lot.Good);
        var activeShift = actor?.IsOperator == true && order.ClosedAt is null
            ? await ResolveShiftAsync(order, clock.GetUtcNow(), cancellationToken) : null;
        if (activeShift?.ClosedAt is not null) activeShift = null;
        var canEnterLateAsSupervisor = actor?.IsSupervisor == true
            && (IsAssignedSupervisor(order.Shift, actor)
                || await repository.IsLineSupervisorAsync(order.LineId, actor.Id, cancellationToken));
        return new(Summary(order), lots, alternatives, active, good, lots.Sum(lot => lot.Scrap), good >= order.TargetQuantity)
        {
            ActivityVersion = order.ActivityVersion,
            CanReportProduction = activeShift is not null && (!order.RequiresInventoryControl || order.Inventory is not null),
            Inventory = await GetInventoryDetailsAsync(order, actor, cancellationToken),
            ActiveShiftId = activeShift?.Id,
            ActiveShiftCode = activeShift?.Code,
            CanClose = actor is not null && IsAssignedSupervisor(order.Shift, actor) && order.StartedAt is not null && order.ClosedAt is null,
            EditableReports = actor is null ? new HashSet<Guid>() : order.PartLots
                .SelectMany(lot => lot.Reports.Where(report => CanAdjust(order, lot, report.Shift, actor, report.RecordedBy)))
                .Select(report => report.Id).ToHashSet(),
            LotsAcceptingMissingReports = order.PartLots
                .Where(lot => canEnterLateAsSupervisor || (actor?.IsOperator == true
                    && order.ClosedAt is null && lot.ClosedAt is null))
                .Select(lot => lot.Id).ToHashSet()
        };
    }

    public Task<LotDetails> SelectMaterialAsync(SelectMaterial command, CancellationToken cancellationToken = default)
    {
        EnsureRequest(command.RequestId, command.Actor);
        return repository.ChangeAsync(command.OrderId, async (order, token) =>
        {
            var repeated = order.PartLots.SingleOrDefault(lot => lot.OpenRequestId == command.RequestId);
            if (repeated is not null)
            {
                if (repeated.MaterialLotId != command.MaterialId || repeated.PreviousPartLotId != command.ExpectedPartLotId
                    || repeated.OpenedBy != command.Actor)
                    throw Conflict("Bu onay daha önce farklı bilgilerle kaydedildi.");
                return Details(repeated);
            }

            EnsureOrderOpen(order);
            var active = order.PartLots.SingleOrDefault(lot => lot.ClosedAt is null);
            if (active?.Id != command.ExpectedPartLotId)
                throw Conflict("Aktif parça lotu değişti. Güncel lotu kontrol edip tekrar onayla.");

            var material = await repository.GetMaterialAsync(command.MaterialId, token)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Sac lotu bulunamadı.");
            EnsureMaterialAvailable(material);
            if (active is not null && active.MaterialLotId == material.Id && !IsQuarantined(active))
                throw Conflict("Bu sac lotu zaten aktif.");

            var now = clock.GetUtcNow();
            await RequireOpenShiftAsync(order, now, token);
            if (order.StartedAt is null)
                await ReserveOrderMaterialsAsync(order, now, token);

            var sequence = order.PartLots.Count == 0 ? 1 : order.PartLots.Max(lot => lot.Sequence) + 1;
            var next = new PartLot
            {
                Id = Guid.NewGuid(),
                Code = $"PL-{order.Number}-{sequence:D3}",
                Sequence = sequence,
                WorkOrderId = order.Id,
                MaterialLotId = material.Id,
                MaterialLot = material,
                OpenRequestId = command.RequestId,
                PreviousPartLotId = active?.Id,
                OpenedAt = now,
                OpenedBy = command.Actor
            };
            if (active is not null) active.ClosedAt = now;
            order.StartedAt ??= now;
            order.PartLots.Add(next);
            order.ActivityVersion++;
            return Details(next);
        }, cancellationToken);
    }

    public Task<ReportDetails> RecordAsync(RecordProduction command, CancellationToken cancellationToken = default)
    {
        EnsureRequest(command.RequestId, command.Actor);
        EnsureQuantities(command.Good, command.Scrap);

        return repository.ChangeAsync(command.OrderId, async (order, token) =>
        {
            var repeated = ReplayedReport(order, command);
            if (repeated is not null) return Details(repeated);

            EnsureOrderOpen(order);
            var lot = FindLot(order, command.PartLotId);
            if (lot.ClosedAt is not null)
                throw new ProductionRuleException(ProductionError.Closed, "Parça lotu kapandı. Güncel lotu kontrol et.");
            EnsureMaterialAvailable(await GetSourceMaterialAsync(lot, token));
            EnsurePartLotAvailable(lot);

            var now = clock.GetUtcNow();
            var shift = await RequireOpenShiftAsync(order, now, token);
            if (command.ExpectedShiftId is { } expectedShift && expectedShift != shift.Id)
                throw Conflict("Vardiya değişti. Önceki vardiyanın üretimini girmek için Eksik bildirim ekle seçeneğini kullan.");
            return AddReport(order, lot, shift, command, now, now);
        }, cancellationToken);
    }

    private static ProductionReport? ReplayedReport(WorkOrder order, RecordProduction command,
        DateTimeOffset? producedAt = null, string? reason = null)
    {
        var existing = order.PartLots.SelectMany(lot => lot.Reports).SingleOrDefault(report => report.RequestId == command.RequestId);
        if (existing is not null && (existing.PartLotId != command.PartLotId || existing.GoodQuantity != command.Good
                || existing.ScrapQuantity != command.Scrap || existing.RecordedBy != command.Actor
                || existing.EntryReason != reason || producedAt is { } requestedTime && existing.ProducedAt != requestedTime
                || command.ExpectedShiftId is { } expectedShift && existing.ShiftId != expectedShift))
            throw Conflict("Bu bildirim daha önce farklı bilgilerle kaydedildi.");
        return existing;
    }

    private static ReportDetails AddReport(WorkOrder order, PartLot lot, Shift shift, RecordProduction command,
        DateTimeOffset producedAt, DateTimeOffset recordedAt, string? reason = null)
    {
        var report = new ProductionReport
        {
            Id = Guid.NewGuid(),
            WorkOrderId = order.Id,
            PartLotId = lot.Id,
            ShiftId = shift.Id,
            Shift = shift,
            RequestId = command.RequestId,
            GoodQuantity = command.Good,
            ScrapQuantity = command.Scrap,
            ProducedAt = producedAt,
            RecordedAt = recordedAt,
            RecordedBy = command.Actor,
            EntryReason = reason
        };
        lot.Reports.Add(report);
        return CompleteReportChange(order, lot, report, recordedAt);
    }

    private async Task<MaterialLot> GetSourceMaterialAsync(PartLot lot, CancellationToken token)
        => await repository.GetMaterialAsync(lot.MaterialLotId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Kaynak sac lotu bulunamadı.");

    private static PartLot FindLot(WorkOrder order, Guid lotId)
        => order.PartLots.SingleOrDefault(lot => lot.Id == lotId)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Parça lotu bu iş emrinde bulunamadı.");

    private static void EnsureQuantities(int good, int scrap)
    {
        if (good < 0 || scrap < 0 || good == 0 && scrap == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Adetler negatif olamaz. En az bir parça bildir.");
    }

    public async Task<TraceDetails?> TraceAsync(string lotCode, CancellationToken cancellationToken = default)
    {
        var code = lotCode.Trim().ToUpperInvariant();
        var order = await repository.FindOrderByLotAsync(code, cancellationToken);
        var lot = order?.PartLots.SingleOrDefault(item => item.Code == code);
        return order is not null && lot is not null ? new(Summary(order), Details(lot)) : null;
    }

    private static void EnsureRequest(Guid requestId, string actor)
    {
        if (requestId == Guid.Empty || string.IsNullOrWhiteSpace(actor))
            throw Conflict("İşlem kimliği geçersiz. Sayfayı yenileyip tekrar dene.");
    }

    private static void EnsureOrderOpen(WorkOrder order)
    {
        if (order.ClosedAt is not null)
            throw new ProductionRuleException(ProductionError.Closed, "İş emri kapalı.");
    }

    private static void EnsureMaterialAvailable(MaterialLot material)
    {
        if (material.BlockedAt is not null)
            throw new ProductionRuleException(ProductionError.BlockedMaterial, "Bu sac lotu bloke edilmiş.");
    }

    private static ProductionRuleException Conflict(string message) => new(ProductionError.Conflict, message);
    private static OrderSummary Summary(WorkOrder order)
        => new(order.Id, order.Number, order.Product.Name, order.Line.Name, order.Shift.Code, order.TargetQuantity, order.ClosedAt, order.ClosedBy);

    private static LotDetails Details(PartLot lot)
    {
        var reports = lot.Reports.OrderByDescending(report => report.RecordedAt).ThenBy(report => report.Id)
            .Select(Details).ToArray();
        var quality = lot.Review is { } review
            ? new LotQualityDetails(review.QueuedAt, review.Decision, review.DecisionReason)
            : null;
        var directBlock = lot.DirectBlockedAt is { } blockedAt
            ? new PartLotBlockDetails(blockedAt, lot.DirectBlockReason!, lot.DirectBlockedBy!)
            : null;
        return new(lot.Id, lot.Code, lot.MaterialLot.Code, lot.ClosedAt,
            reports.Sum(report => (long)report.Good), reports.Sum(report => (long)report.Scrap),
            reports, quality, directBlock, IsQuarantined(lot));
    }

    private static ReportDetails Details(ProductionReport report)
    {
        var revisions = report.Revisions.OrderBy(item => item.Version)
            .Select(item => new RevisionDetails(item.Version, item.PreviousGood, item.PreviousScrap,
                item.Good, item.Scrap, item.Reason, item.ChangedBy, item.ChangedAt, item.AdditionalQualityScrap)).ToArray();
        var totals = ProductionReportQuantities.From(report);
        var version = revisions.LastOrDefault()?.Version ?? 0;
        var message = report.ErpMessages.SingleOrDefault(item => item.Version == version);
        return new(report.Id, totals.Good, totals.Scrap,
            report.ProducedAt, report.RecordedAt, report.RecordedBy)
        {
            ShiftId = report.ShiftId,
            ShiftCode = report.Shift.Code,
            Version = version,
            ErpDelivery = message is null ? null : DeliveryDetails(message),
            EntryReason = report.EntryReason,
            Revisions = revisions,
            ReportedGood = totals.ReportedGood,
            ReportedScrap = totals.ReportedScrap,
            QualityScrap = totals.QualityScrap
        };
    }
}
