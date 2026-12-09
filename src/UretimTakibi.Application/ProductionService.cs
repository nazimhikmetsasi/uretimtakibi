using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed class ProductionService(IProductionRepository repository, TimeProvider clock)
{
    public async Task<IReadOnlyList<OrderSummary>> ListAsync(CancellationToken cancellationToken = default)
        => (await repository.ListAsync(cancellationToken)).Select(Summary).ToArray();

    public async Task<OrderDetails?> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await repository.GetOrderAsync(orderId, cancellationToken);
        if (order is null) return null;

        var materials = await repository.ListMaterialsAsync(cancellationToken);
        var lots = order.PartLots.OrderBy(lot => lot.Sequence).Select(Details).ToArray();
        var active = lots.SingleOrDefault(lot => lot.ClosedAt is null);
        var alternatives = materials.Where(lot => lot.Code != active?.MaterialCode)
            .Select(lot => new MaterialOption(lot.Id, lot.Code)).ToArray();
        var good = lots.Sum(lot => lot.Good);
        return new(Summary(order), lots, alternatives, active, good, lots.Sum(lot => lot.Scrap), good >= order.TargetQuantity);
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

            EnsureOpen(order);
            var active = order.PartLots.SingleOrDefault(lot => lot.ClosedAt is null);
            if (active?.Id != command.ExpectedPartLotId)
                throw Conflict("Aktif parça lotu değişti. Güncel lotu kontrol edip tekrar onayla.");

            var material = await repository.GetMaterialAsync(command.MaterialId, token)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Sac lotu bulunamadı.");
            EnsureMaterialAvailable(material);
            if (active?.MaterialLotId == material.Id)
                throw Conflict("Bu sac lotu zaten aktif.");

            var now = clock.GetUtcNow();
            var sequence = order.PartLots.Count == 0 ? 1 : order.PartLots.Max(lot => lot.Sequence) + 1;
            var next = new PartLot
            {
                Id = Guid.NewGuid(), Code = $"PL-{order.Number}-{sequence:D3}", Sequence = sequence,
                WorkOrderId = order.Id, MaterialLotId = material.Id, MaterialLot = material,
                OpenRequestId = command.RequestId, PreviousPartLotId = active?.Id,
                OpenedAt = now, OpenedBy = command.Actor
            };
            if (active is not null) active.ClosedAt = now;
            order.StartedAt ??= now;
            order.PartLots.Add(next);
            return Details(next);
        }, cancellationToken);
    }

    public Task<ReportDetails> RecordAsync(RecordProduction command, CancellationToken cancellationToken = default)
    {
        EnsureRequest(command.RequestId, command.Actor);
        if (command.Good < 0 || command.Scrap < 0 || command.Good == 0 && command.Scrap == 0)
            throw new ProductionRuleException(ProductionError.InvalidQuantity, "Adetler negatif olamaz. En az bir parça bildir.");

        return repository.ChangeAsync(command.OrderId, (order, _) =>
        {
            var repeated = order.PartLots.SelectMany(lot => lot.Reports)
                .SingleOrDefault(report => report.RequestId == command.RequestId);
            if (repeated is not null)
            {
                if (repeated.PartLotId != command.PartLotId || repeated.GoodQuantity != command.Good
                    || repeated.ScrapQuantity != command.Scrap || repeated.RecordedBy != command.Actor)
                    throw Conflict("Bu bildirim daha önce farklı bilgilerle kaydedildi.");
                return Task.FromResult(Details(repeated));
            }

            EnsureOpen(order);
            var lot = order.PartLots.SingleOrDefault(lot => lot.Id == command.PartLotId)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Parça lotu bu iş emrinde bulunamadı.");
            if (lot.ClosedAt is not null)
                throw new ProductionRuleException(ProductionError.Closed, "Parça lotu kapandı. Güncel lotu kontrol et.");
            EnsureMaterialAvailable(lot.MaterialLot);

            var now = clock.GetUtcNow();
            var report = new ProductionReport
            {
                Id = Guid.NewGuid(), WorkOrderId = order.Id, PartLotId = lot.Id,
                ShiftId = order.ShiftId, RequestId = command.RequestId, GoodQuantity = command.Good,
                ScrapQuantity = command.Scrap, ProducedAt = now, RecordedAt = now, RecordedBy = command.Actor
            };
            lot.Reports.Add(report);
            return Task.FromResult(Details(report));
        }, cancellationToken);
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

    private static void EnsureOpen(WorkOrder order)
    {
        if (order.ClosedAt is not null || order.Shift.ClosedAt is not null)
            throw new ProductionRuleException(ProductionError.Closed, "İş emri veya vardiya kapalı.");
    }

    private static void EnsureMaterialAvailable(MaterialLot material)
    {
        if (material.BlockedAt is not null)
            throw new ProductionRuleException(ProductionError.BlockedMaterial, "Bu sac lotu bloke edilmiş.");
    }

    private static ProductionRuleException Conflict(string message) => new(ProductionError.Conflict, message);
    private static OrderSummary Summary(WorkOrder order)
        => new(order.Id, order.Number, order.Product.Name, order.Line.Name, order.Shift.Code, order.TargetQuantity);

    private static LotDetails Details(PartLot lot)
        => new(lot.Id, lot.Code, lot.MaterialLot.Code, lot.ClosedAt,
            lot.Reports.Sum(report => (long)report.GoodQuantity), lot.Reports.Sum(report => (long)report.ScrapQuantity),
            lot.Reports.OrderByDescending(report => report.RecordedAt).ThenBy(report => report.Id).Select(Details).ToArray());

    private static ReportDetails Details(ProductionReport report)
        => new(report.Id, report.GoodQuantity, report.ScrapQuantity, report.ProducedAt, report.RecordedAt, report.RecordedBy);
}
