using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public sealed partial class ShiftSchedulingService
{
    public Task<Guid> StartDowntimeAsync(Guid lineId, Guid requestId, DowntimeCause cause, string? detail,
        ProductionActor actor, CancellationToken token = default)
        => SaveDowntime(lineId, requestId, cause, detail, null, null, null, actor, token);

    public Task<Guid> RecordMissingDowntimeAsync(Guid lineId, Guid requestId, DateTimeOffset start, DateTimeOffset end,
        DowntimeCause cause, string? detail, string reason, ProductionActor actor, CancellationToken token = default)
        => SaveDowntime(lineId, requestId, cause, detail, start.ToUniversalTime(), end.ToUniversalTime(),
            ProductionService.RequireReason(reason), actor, token);

    public Task<Guid> StopDowntimeAsync(Guid lineId, Guid id, ProductionActor actor, CancellationToken token = default)
    {
        RequireOperator(actor);
        return repository.ChangeAsync(lineId, async ct =>
        {
            var item = await repository.FindDowntimeAsync(lineId, id, ct)
                ?? throw new ProductionRuleException(ProductionError.NotFound, "Duruş kaydı bu hatta bulunamadı.");
            if (item.EndedAt is not null) return item.Id;
            var now = clock.GetUtcNow();
            if (now <= item.StartedAt) throw InvalidTime("Bitiş zamanı duruşun başlangıcından sonra olmalı.");
            item.EndedAt = now;
            item.EndedBy = actor.Id;
            return item.Id;
        }, token);
    }

    private Task<Guid> SaveDowntime(Guid lineId, Guid requestId, DowntimeCause cause, string? detail,
        DateTimeOffset? suppliedStart, DateTimeOffset? end, string? reason, ProductionActor actor, CancellationToken token)
    {
        RequireOperator(actor);
        if (requestId == Guid.Empty) throw Conflict("İşlem kimliği geçersiz. Sayfayı yenileyip tekrar dene.");
        if (!Enum.IsDefined(cause))
            throw new ProductionRuleException(ProductionError.InvalidReason, "Geçerli bir duruş nedeni seç.");
        detail = string.IsNullOrWhiteSpace(detail) ? null : ProductionService.RequireReason(detail);
        if (cause == DowntimeCause.Other && detail is null)
            throw new ProductionRuleException(ProductionError.InvalidReason, "Diğer neden için açıklama yaz.");

        return repository.ChangeAsync(lineId, async ct =>
        {
            var existing = await repository.FindDowntimeAsync(lineId, requestId, ct);
            if (existing is not null)
            {
                if (existing.Cause != cause || existing.Detail != detail || existing.RecordedBy != actor.Id
                    || existing.EntryReason != reason || (suppliedStart is { } time && (existing.StartedAt != time || existing.EndedAt != end)))
                    throw Conflict("Bu duruş isteği daha önce farklı bilgilerle kaydedildi.");
                return existing.Id;
            }

            var now = clock.GetUtcNow();
            var start = suppliedStart ?? now;
            if (end is { } finished && (finished <= start || finished > now))
                throw InvalidTime("Duruş bitişi başlangıçtan sonra olmalı ve gelecekte olamaz.");
            if (await repository.HasDowntimeOverlapAsync(lineId, start, end, ct))
                throw Conflict("Bu süre aynı hattın açık veya geçmiş bir duruşuyla çakışıyor.");

            repository.Add(new LineDowntime
            {
                LineId = lineId,
                Id = requestId,
                StartedAt = start,
                EndedAt = end,
                RecordedBy = actor.Id,
                RecordedAt = now,
                Cause = cause,
                Detail = detail,
                EntryReason = reason,
                EndedBy = end is null ? null : actor.Id
            });
            return requestId;
        }, token);
    }

    private static void RequireOperator(ProductionActor actor)
    {
        if (!actor.IsOperator || string.IsNullOrWhiteSpace(actor.Id))
            throw Forbidden("Duruş kaydını operatör yapabilir.");
    }
}
