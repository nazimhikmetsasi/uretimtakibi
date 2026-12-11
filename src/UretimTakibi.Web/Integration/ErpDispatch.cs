using System.Net.Http.Json;
using System.Text.Json;
using UretimTakibi.Application;
using UretimTakibi.Infrastructure;

namespace UretimTakibi.Web.Integration;

internal static class ErpDispatch
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var configuredUrl = configuration["Erp:SimulatorUrl"];
        if (string.IsNullOrWhiteSpace(configuredUrl)) return;

        var key = configuration["Erp:ProductionResultKey"];
        if (!ErpApiKey.IsConfigured(key))
            throw new InvalidOperationException("Erp:ProductionResultKey en az 32 karakterli olmalı.");
        if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out var url)
            || (url.Scheme != "https" && !(url.IsLoopback && url.Scheme == "http"))
            || !string.IsNullOrEmpty(url.UserInfo))
            throw new InvalidOperationException("Erp:SimulatorUrl yerel bir HTTP veya HTTPS adresi olmalı.");

        services.AddScoped<IErpDispatchRepository, SqlErpDispatchRepository>();
        services.AddScoped<ErpDispatchService>();
        services.AddHttpClient<IErpProductionTransport, HttpErpProductionTransport>(client =>
        {
            client.BaseAddress = url;
            client.Timeout = TimeSpan.FromSeconds(10);
            client.MaxResponseContentBufferSize = 4096;
            client.DefaultRequestHeaders.Add(ErpApiKey.HeaderName, key);
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        services.AddHostedService<ErpDispatchWorker>();
    }
}

internal sealed class HttpErpProductionTransport(HttpClient client) : IErpProductionTransport
{
    public async Task<string?> SendAsync(ErpProductionResult snapshot, CancellationToken token)
    {
        try
        {
            using var response = await client.PostAsJsonAsync("/api/production-results", snapshot, token);
            if (!response.IsSuccessStatusCode) return $"ERP HTTP {(int)response.StatusCode} döndürdü.";

            var receipt = await response.Content.ReadFromJsonAsync<ErpReceiptAcknowledgement>(cancellationToken: token);
            var matches = receipt is not null && receipt.ReportId == snapshot.ReportId && receipt.Version == snapshot.Version
                && receipt.Outcome is "applied" or "repeated" or "stale";
            return matches ? null : "ERP teyidi bildirimle eşleşmedi.";
        }
        catch (JsonException)
        {
            return "ERP teyidi okunamadı.";
        }
        catch (HttpRequestException)
        {
            return "ERP bağlantısı kurulamadı veya yanıt alınamadı.";
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return "ERP yanıt süresi aşıldı.";
        }
    }
}

internal sealed class ErpDispatchWorker(IServiceScopeFactory scopes, ILogger<ErpDispatchWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ErpDispatchService>().DispatchAsync(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "ERP gönderim kuyruğu işlenemedi. Sonraki döngüde tekrar kontrol edilecek.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
