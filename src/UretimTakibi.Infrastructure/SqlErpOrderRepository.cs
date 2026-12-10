using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

public sealed class SqlErpOrderRepository(ProductionDbContext database) : IErpOrderRepository
{
    public async Task<ErpIntakeResult> ReceiveAsync(string number, string lineCode,
        Func<WorkOrder?, Guid?, CancellationToken, Task<ErpIntakeResult>> receive, CancellationToken token)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        var lineId = await database.Set<ProductionLine>().Where(line => line.Code == lineCode)
            .Select(line => (Guid?)line.Id).SingleOrDefaultAsync(token);
        if (lineId is { } id && !await ProductionLineLock.AcquireAsync(database, id, token))
            lineId = null;

        // Lock the unique number key or its gap so two first deliveries cannot both insert.
        var exists = await database.Database.SqlQuery<Guid>(
            $"""
            SELECT [Id] AS [Value]
            FROM [dbo].[WorkOrders] WITH (UPDLOCK, HOLDLOCK, INDEX([IX_WorkOrders_Number]))
            WHERE [Number] = {number}
            """).AnyAsync(token);
        var existing = exists
            ? await database.WorkOrders.AsNoTracking().Include(order => order.Line).Include(order => order.Product)
                .Include(order => order.Shift).SingleAsync(order => order.Number == number, token)
            : null;

        var result = await receive(existing, lineId, token);
        if (result.Status == ErpIntakeStatus.Created) await database.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return result;
    }

    public async Task<ErpRouting?> FindRoutingAsync(Guid lineId, string productCode, string shiftCode, CancellationToken token)
    {
        var candidates = await (from shift in database.Set<Shift>()
                                join line in database.Set<ProductionLine>() on shift.LineId equals (Guid?)line.Id
                                from product in database.Set<Product>()
                                where line.Id == lineId && shift.Code == shiftCode && product.Code == productCode
                                orderby shift.Id
                                select new ErpRouting(line, product, shift)).Take(2).ToListAsync(token);

        return candidates.Count == 1 ? candidates[0] : null;
    }

    public void Add(WorkOrder order) => database.WorkOrders.Add(order);
}
