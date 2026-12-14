using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace UretimTakibi.Infrastructure;

internal static class StockWriteConflict
{
    public static bool IsConcurrent(Exception error) => error is DbUpdateConcurrencyException
        or DbUpdateException { InnerException: SqlException { Number: 1205 or 2601 or 2627 } }
        or SqlException { Number: 1205 };
}
