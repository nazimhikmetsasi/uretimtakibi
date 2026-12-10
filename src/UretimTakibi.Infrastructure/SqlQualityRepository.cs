using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlQualityRepository(ProductionDbContext database) : IQualityRepository
{
    public async Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken token)
        => await database.MaterialLots.AsNoTracking().OrderBy(material => material.Code).ToListAsync(token);

    public async Task<IReadOnlyList<QualityReviewItem>> ListReviewsAsync(CancellationToken token)
        => await (from review in database.Set<PartLotReview>().AsNoTracking()
                  join lot in database.Set<PartLot>() on review.PartLotId equals lot.Id
                  join material in database.MaterialLots on lot.MaterialLotId equals material.Id
                  join order in database.WorkOrders on lot.WorkOrderId equals order.Id
                  orderby review.Decision.HasValue, review.QueuedAt, lot.Code
                  select new QualityReviewItem(lot.Id, lot.Code, material.Code, order.Id, order.Number,
                      review.QueuedAt, review.Decision, review.DecidedAt, review.DecisionReason)).ToListAsync(token);

    public async Task BlockAsync(Guid materialId, Action<MaterialLot, IReadOnlyList<PartLot>> apply, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        var material = await MaterialLotLock.LoadAsync(database, materialId, token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "Sac lotu bulunamadı.");
        var affected = material.BlockedAt is null
            ? await database.Set<PartLot>().Include(lot => lot.Review)
                .Where(lot => lot.MaterialLotId == materialId && lot.Reports.Any()).ToListAsync(token)
            : [];

        apply(material, affected);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    public async Task DecideAsync(Guid partLotId, Action<PartLotReview> apply, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        var review = await database.Set<PartLotReview>()
            .FromSql($"""SELECT * FROM [dbo].[PartLotReviews] WITH (UPDLOCK, HOLDLOCK) WHERE [PartLotId] = {partLotId}""")
            .SingleOrDefaultAsync(token)
            ?? throw new ProductionRuleException(ProductionError.NotFound, "İnceleme kaydı bulunamadı.");

        apply(review);
        await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }
}
