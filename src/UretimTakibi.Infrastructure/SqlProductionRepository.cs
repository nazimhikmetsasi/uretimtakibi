using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlProductionRepository(ProductionDbContext database) : IProductionRepository
{
    public async Task<IReadOnlyList<WorkOrder>> ListAsync(CancellationToken cancellationToken)
        => await database.WorkOrders.AsNoTracking().Include(order => order.Line).Include(order => order.Product)
            .Include(order => order.Shift).OrderBy(order => order.Number).ToListAsync(cancellationToken);

    public Task<WorkOrder?> GetOrderAsync(Guid orderId, CancellationToken cancellationToken)
        => OrderQuery().AsNoTrackingWithIdentityResolution().SingleOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    public Task<WorkOrder?> FindOrderByLotAsync(string lotCode, CancellationToken cancellationToken)
        => OrderQuery().AsNoTrackingWithIdentityResolution()
            .SingleOrDefaultAsync(order => order.PartLots.Any(lot => lot.Code == lotCode), cancellationToken);

    public async Task<IReadOnlyList<MaterialLot>> ListMaterialsAsync(CancellationToken cancellationToken)
        => await database.MaterialLots.AsNoTracking().Where(lot => lot.BlockedAt == null)
            .OrderBy(lot => lot.Code).ToListAsync(cancellationToken);

    public Task<MaterialLot?> GetMaterialAsync(Guid materialId, CancellationToken cancellationToken)
        => MaterialLotLock.LoadAsync(database, materialId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, long>> GetShippedLotQuantitiesAsync(Guid orderId, CancellationToken token)
    {
        var quantities = await (from line in database.Set<ShipmentLine>().AsNoTracking()
                                join shipment in database.Set<Shipment>() on line.ShipmentId equals shipment.Id
                                where line.PartLot != null && line.PartLot.WorkOrderId == orderId
                                    && shipment.Status == ShipmentStatus.Shipped
                                group line by line.PartLotId!.Value into lot
                                select new { Id = lot.Key, Quantity = lot.Sum(line => line.Quantity) }).ToListAsync(token);
        return quantities.ToDictionary(lot => lot.Id, lot => decimal.ToInt64(lot.Quantity));
    }

    public Task<PartLotReview?> GetReviewAsync(Guid partLotId, CancellationToken cancellationToken)
        => database.Set<PartLotReview>().SingleOrDefaultAsync(item => item.PartLotId == partLotId, cancellationToken);

    public Task<Shift?> FindPlannedShiftAsync(Guid lineId, DateTimeOffset producedAt, CancellationToken token)
        => database.Set<Shift>().Include(shift => shift.Supervisors)
            .SingleOrDefaultAsync(shift => shift.LineId == lineId
                && shift.Plans.Any(plan => plan.StartsAt <= producedAt && producedAt < plan.EndsAt
                    && !shift.Plans.Any(later => later.Version > plan.Version)), token);

    public Task<bool> HasPlannedShiftsAsync(Guid lineId, CancellationToken token)
        => database.Set<Shift>().AnyAsync(shift => shift.LineId == lineId && shift.Plans.Any(), token);

    public Task<bool> IsLineSupervisorAsync(Guid lineId, string actorId, CancellationToken token)
        => SqlShiftSchedulingRepository.IsAssignedToLineAsync(database, lineId, actorId, token);

    public async Task<TResult> ChangeAsync<TResult>(
        Guid orderId, Func<WorkOrder, CancellationToken, Task<TResult>> change, CancellationToken cancellationToken)
    {
        try
        {
            return await ChangeCoreAsync(orderId, change, cancellationToken);
        }
        catch (Exception error) when (StockWriteConflict.IsConcurrent(error))
        {
            database.ChangeTracker.Clear();
            throw new ProductionRuleException(ProductionError.Conflict, "İş emri veya stok başka bir işlemle değişti. Yenileyip tekrar deneyin.");
        }
        catch
        {
            database.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<TResult> ChangeCoreAsync<TResult>(
        Guid orderId, Func<WorkOrder, CancellationToken, Task<TResult>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var lineId = await database.WorkOrders.Where(item => item.Id == orderId)
            .Select(item => (Guid?)item.LineId).SingleOrDefaultAsync(cancellationToken);
        // Take the same lock as the scheduler before choosing a shift or updating the work order.
        if (lineId is null || !await ProductionLineLock.AcquireAsync(database, lineId.Value, cancellationToken))
            throw new ProductionRuleException(ProductionError.NotFound, "İş emri veya üretim hattı bulunamadı.");

        // The SQL Server lock serializes updates and retries for one work order.
        var locked = await database.Database.SqlQuery<Guid>(
            $"""SELECT [Id] AS [Value] FROM [dbo].[WorkOrders] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {orderId}""")
            .AnyAsync(cancellationToken);
        if (!locked)
            throw new ProductionRuleException(ProductionError.NotFound, "İş emri bulunamadı.");

        var order = await OrderQuery().SingleAsync(item => item.Id == orderId, cancellationToken);
        var current = order.PartLots.SingleOrDefault(lot => lot.ClosedAt is null);
        var result = await change(order, cancellationToken);

        // Release the filtered active-lot key before inserting the replacement, within one transaction.
        if (current?.ClosedAt is not null && order.ClosedAt is null)
        {
            database.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                database.Entry(current).Property(lot => lot.ClosedAt).IsModified = true;
                await database.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                database.ChangeTracker.AutoDetectChangesEnabled = true;
            }
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    private IQueryable<WorkOrder> OrderQuery()
        => database.WorkOrders.AsSingleQuery().Include(order => order.Line).Include(order => order.Product).Include(order => order.Shift)
            .Include(order => order.Inventory).ThenInclude(inventory => inventory!.Warehouse)
            .Include(order => order.Inventory).ThenInclude(inventory => inventory!.Materials).ThenInclude(item => item.Product)
            .Include(order => order.PartLots).ThenInclude(lot => lot.MaterialLot)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Review)
            .Include(order => order.Shift).ThenInclude(shift => shift.Supervisors)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Reports).ThenInclude(report => report.Shift)
                .ThenInclude(shift => shift.Supervisors)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Reports).ThenInclude(report => report.Revisions)
            .Include(order => order.PartLots).ThenInclude(lot => lot.Reports)
                .ThenInclude(report => report.ErpMessages.OrderByDescending(message => message.Version).Take(1));
}
