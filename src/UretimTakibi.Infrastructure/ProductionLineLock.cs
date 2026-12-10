using Microsoft.EntityFrameworkCore;

namespace UretimTakibi.Infrastructure;

internal static class ProductionLineLock
{
    public static Task<bool> AcquireAsync(ProductionDbContext database, Guid lineId, CancellationToken token)
        => database.Database.SqlQuery<Guid>(
            $"""SELECT [Id] AS [Value] FROM [dbo].[ProductionLine] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {lineId}""")
            .AnyAsync(token);
}
