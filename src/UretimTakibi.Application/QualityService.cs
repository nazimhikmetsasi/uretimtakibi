using UretimTakibi.Domain;

namespace UretimTakibi.Application;

public interface IQualityRepository
{
    Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken token);
    Task<IReadOnlyList<QualityReviewItem>> ListReviewsAsync(CancellationToken token);
    Task BlockAsync(Guid materialId, Action<MaterialLot, IReadOnlyList<PartLot>> apply, CancellationToken token);
    Task DecideAsync(Guid partLotId, Action<PartLotReview> apply, CancellationToken token);
}

public sealed record QualityReviewItem(Guid PartLotId, string PartCode, string MaterialCode,
    Guid WorkOrderId, string WorkOrderNumber, DateTimeOffset QueuedAt, QualityDisposition? Decision,
    DateTimeOffset? DecidedAt, string? DecisionReason);

public sealed record QualityMaterial(Guid Id, string Code, DateTimeOffset? BlockedAt, string? BlockReason);
public sealed record QualityOverview(IReadOnlyList<QualityMaterial> Materials, IReadOnlyList<QualityReviewItem> Reviews,
    DateTimeOffset ObservedAt);
public sealed record LotQualityDetails(DateTimeOffset QueuedAt, QualityDisposition? Decision, string? DecisionReason);

public sealed class QualityService(IQualityRepository repository, TimeProvider clock)
{
    public async Task<QualityOverview> GetOverviewAsync(CancellationToken token)
    {
        var materials = await repository.ListMaterialsAsync(token);
        var reviews = await repository.ListReviewsAsync(token);
        return new(materials.Select(item => new QualityMaterial(item.Id, item.Code, item.BlockedAt, item.BlockReason)).ToArray(),
            reviews, clock.GetUtcNow());
    }

    public Task BlockMaterialAsync(Guid materialId, string reason, string actor, CancellationToken token = default)
    {
        EnsureActor(actor);
        var note = ProductionService.RequireReason(reason);
        return repository.BlockAsync(materialId, (material, affected) =>
        {
            if (material.BlockedAt is not null)
            {
                if (material.BlockedBy == actor && material.BlockReason == note) return;
                throw new ProductionRuleException(ProductionError.Conflict, "Bu sac lotu zaten bloke edilmiş.");
            }

            var now = clock.GetUtcNow();
            material.BlockedAt = now;
            material.BlockReason = note;
            material.BlockedBy = actor;
            foreach (var lot in affected)
                QueueReview(lot, now);
        }, token);
    }

    public Task DecideAsync(Guid partLotId, QualityDisposition disposition, string reason, string actor, CancellationToken token = default)
    {
        EnsureActor(actor);
        if (disposition is not (QualityDisposition.Quarantined or QualityDisposition.Cleared))
            throw new ProductionRuleException(ProductionError.InvalidDecision, "Bir kalite kararı seç.");
        var note = ProductionService.RequireReason(reason);

        return repository.DecideAsync(partLotId, review =>
        {
            if (review.Decision is not null)
            {
                if (review.Decision == disposition && review.DecidedBy == actor && review.DecisionReason == note) return;
                throw new ProductionRuleException(ProductionError.Conflict, "Bu parça lotunun kalite kararı kaydedilmiş.");
            }

            review.Decision = disposition;
            review.DecidedAt = clock.GetUtcNow();
            review.DecidedBy = actor;
            review.DecisionReason = note;
        }, token);
    }

    internal static void QueueReview(PartLot lot, DateTimeOffset queuedAt)
        => lot.Review ??= new PartLotReview { PartLotId = lot.Id, QueuedAt = queuedAt };

    private static void EnsureActor(string actor)
    {
        if (string.IsNullOrWhiteSpace(actor))
            throw new ProductionRuleException(ProductionError.Forbidden, "Kalite işlemi için geçerli bir kullanıcı gerekli.");
    }
}
