using Microsoft.EntityFrameworkCore;
using UretimTakibi.Domain;

namespace UretimTakibi.Infrastructure;

internal static class MaterialLotLock
{
    public static async Task<MaterialLot?> LoadAsync(ProductionDbContext database, Guid id, CancellationToken token)
    {
        // Production and quality use the same lock until their transaction commits.
        if (!await database.Database.SqlQuery<Guid>(
                $"""SELECT [Id] AS [Value] FROM [dbo].[MaterialLots] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}""")
            .AnyAsync(token))
            return null;

        var tracked = database.MaterialLots.Local.SingleOrDefault(lot => lot.Id == id);
        if (tracked is null) return await database.MaterialLots.SingleAsync(lot => lot.Id == id, token);

        // The order graph might have been loaded before the material lock was acquired.
        await database.Entry(tracked).ReloadAsync(token);
        return tracked;
    }
}
