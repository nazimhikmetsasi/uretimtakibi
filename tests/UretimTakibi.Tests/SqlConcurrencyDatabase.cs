using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using UretimTakibi.Infrastructure;
using Xunit;

namespace UretimTakibi.Tests;

public sealed class SqlConcurrencyDatabase : IAsyncLifetime
{
    private const string ConnectionVariable = "URETIMTAKIBI_SQL_TEST_CONNECTION";
    private readonly string databaseName = $"UretimTakibi_Concurrency_{Guid.NewGuid():N}";
    private string? connectionString;
    private bool ownsDatabase;

    public static bool Enabled => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable));

    public async ValueTask InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(configured))
            return;

        var connection = new SqlConnectionStringBuilder(configured);
        var targetsAnotherDatabase = !string.IsNullOrEmpty(connection.InitialCatalog)
            && !string.Equals(connection.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase);
        if (targetsAnotherDatabase || !string.IsNullOrEmpty(connection.AttachDBFilename))
            throw new InvalidOperationException("The SQL test connection must target master and must not attach a database file.");

        connection.InitialCatalog = "master";
        connection.Pooling = false;
        var token = TestContext.Current.CancellationToken;
        await using (var admin = new SqlConnection(connection.ConnectionString))
        {
            await admin.OpenAsync(token);
            await using var command = admin.CreateCommand();
            command.CommandText = $"CREATE DATABASE [{databaseName}]";
            await command.ExecuteNonQueryAsync(token);
            ownsDatabase = true;
        }

        connection.InitialCatalog = databaseName;
        connectionString = connection.ConnectionString;

        try
        {
            await using var context = CreateContext();
            await context.Database.MigrateAsync(token);
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    internal ProductionDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<ProductionDbContext>()
            .UseSqlServer(connectionString ?? throw new InvalidOperationException("The SQL test database has not been initialized."))
            .AddInterceptors(interceptors).Options);

    public async ValueTask DisposeAsync()
    {
        if (!ownsDatabase)
            return;

        await using var context = CreateContext();
        await context.Database.EnsureDeletedAsync(CancellationToken.None);
        ownsDatabase = false;
    }

    internal async Task<(T First, T Second)> OverlapAsync<T>(
        Func<ProductionDbContext, CancellationToken, Task<T>> firstOperation,
        Func<ProductionDbContext, CancellationToken, Task<T>> secondOperation,
        Func<string, bool> contestedSql)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var commit = new HoldCommit();
        var command = new ObserveRead(contestedSql);

        await using var firstContext = CreateContext(commit);
        await using var secondContext = CreateContext(command);
        // Open both sessions before the first writer takes any locks.
        await firstContext.Database.OpenConnectionAsync(token);
        await secondContext.Database.OpenConnectionAsync(token);

        var first = firstOperation(firstContext, token);
        Task<T>? second = null;
        try
        {
            await WaitForAsync(commit.Entered, first, "the first operation to reach commit", token);
            second = secondOperation(secondContext, token);
            await WaitForAsync(command.Entered, second, "the second session to reach the contested SQL read", token);
        }
        catch
        {
            commit.Release();
            await timeout.CancelAsync();
            try
            {
                await Task.WhenAll(first, second ?? Task.CompletedTask);
            }
            catch
            {
                // Preserve the original checkpoint failure once both sessions have unwound.
            }
            throw;
        }

        commit.Release();
        await Task.WhenAll(first, second!);
        return (await first, await second!);
    }

    private static async Task WaitForAsync(Task checkpoint, Task operation, string description, CancellationToken token)
    {
        var arrived = await Task.WhenAny(checkpoint, operation).WaitAsync(token);
        if (arrived == checkpoint)
            return;
        await operation;
        throw new InvalidOperationException($"The SQL test expected {description} before the operation completed.");
    }

    private sealed class HoldCommit : DbTransactionInterceptor
    {
        private readonly TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Entered => entered.Task;
        public void Release() => release.TrySetResult();

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            entered.TrySetResult();
            await release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class ObserveRead(Func<string, bool> matches) : DbCommandInterceptor
    {
        private readonly TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Entered => entered.Task;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (matches(command.CommandText))
                entered.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }
}
