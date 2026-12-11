using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UretimTakibi.Application;
using UretimTakibi.ErpSimulator;

var builder = WebApplication.CreateBuilder(args);
var key = builder.Configuration["Erp:ProductionResultKey"];
if (!ErpApiKey.IsConfigured(key))
    throw new InvalidOperationException("Erp:ProductionResultKey en az 32 karakterli olmalı.");

var connectionString = builder.Configuration.GetConnectionString("Simulator");
if (string.IsNullOrWhiteSpace(connectionString))
{
    var directory = Path.Combine(builder.Environment.ContentRootPath, ".erp-simulator");
    Directory.CreateDirectory(directory);
    connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(directory, "production-results.db"),
        DefaultTimeout = 5
    }.ToString();
}

builder.Services.AddDbContext<ErpSimulatorDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddScoped<SqliteErpReceiptRepository>();
builder.Services.AddScoped<IErpReceiptRepository>(services => services.GetRequiredService<SqliteErpReceiptRepository>());
builder.Services.AddScoped<ErpReceiptService>();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ErpSimulatorDbContext>().Database.MigrateAsync();
}

var api = app.MapGroup("/api");
api.AddEndpointFilter(async (context, next) =>
{
    var headers = context.HttpContext.Request.Headers;
    if (!headers.TryGetValue(ErpApiKey.HeaderName, out var values) || values.Count != 1
        || values[0] is not { } supplied || !ErpApiKey.Matches(key!, supplied))
        return Results.Unauthorized();
    return await next(context);
});

api.MapPost("/production-results", async (ErpProductionResult snapshot, ErpReceiptService service, CancellationToken token) =>
{
    var outcome = await service.ReceiveAsync(snapshot, token);
    return outcome switch
    {
        ErpReceiptOutcome.Invalid => Results.Problem("Bildirim alanları geçersiz.", statusCode: 400),
        ErpReceiptOutcome.Conflict => Results.Problem("Bildirim kimliği veya sürümü farklı bilgilerle kayıtlı.", statusCode: 409),
        _ => Results.Ok(new ErpReceiptAcknowledgement(outcome.ToString().ToLowerInvariant(), snapshot.ReportId, snapshot.Version))
    };
});
api.MapGet("/production-results/{reportId:guid}", async (Guid reportId, SqliteErpReceiptRepository repository, CancellationToken token) =>
{
    var snapshot = await repository.GetLatestAsync(reportId, token);
    return snapshot is null ? Results.NotFound() : Results.Ok(snapshot);
});
api.MapGet("/work-orders/{externalOrderNumber}/production-totals",
    (string externalOrderNumber, SqliteErpReceiptRepository repository, CancellationToken token)
        => repository.GetTotalsAsync(externalOrderNumber.Trim().ToUpperInvariant(), token));

app.Run();
