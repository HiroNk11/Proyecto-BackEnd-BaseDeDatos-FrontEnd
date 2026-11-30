using ComercioPedidos.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.API;

public sealed class OutboxHostedService(IServiceScopeFactory scopes, IOptions<WebhookOptions> options, ILogger<OutboxHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (options.Value.Enabled) { using var scope = scopes.CreateScope(); await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchBatchAsync(stoppingToken); }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning("Outbox iteration failed ({ErrorType}); events remain pending.", error.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(options.Value.PollSeconds), stoppingToken); } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
