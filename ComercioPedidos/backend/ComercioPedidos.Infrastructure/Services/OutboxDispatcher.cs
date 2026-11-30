using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ComercioPedidos.Infrastructure.Services;

public sealed class OutboxDispatcher(ComercioPedidosDbContext context, HttpClient http, IOptions<WebhookOptions> options)
{
    public static string Sign(string body, string key) => "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(body)));

    public async Task<int> DispatchBatchAsync(CancellationToken cancellationToken = default)
    {
        var config = options.Value;
        if (!config.Enabled) return 0;
        var now = DateTime.UtcNow;
        // The conditional UPDATE below is the claim boundary, not this candidate read.
        var ids = await context.OutboxEvents.AsNoTracking().Where(e =>
            (e.EstadoEnvio == "Pendiente" && e.ProximoIntentoUtc <= now || e.EstadoEnvio == "EnProceso" && e.LeaseUntilUtc <= now) && e.Intentos < config.MaxAttempts)
            .OrderBy(e => e.FechaUtc).ThenBy(e => e.EventId).Take(config.BatchSize).Select(e => e.EventId).ToListAsync(cancellationToken);
        var delivered = 0;
        foreach (var id in ids)
        {
            var lease = Guid.NewGuid();
            now = DateTime.UtcNow;
            var claimed = await context.OutboxEvents.Where(e => e.EventId == id && e.Intentos < config.MaxAttempts &&
                (e.EstadoEnvio == "Pendiente" && e.ProximoIntentoUtc <= now || e.EstadoEnvio == "EnProceso" && e.LeaseUntilUtc <= now))
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.EstadoEnvio, "EnProceso").SetProperty(e => e.LeaseId, lease)
                    .SetProperty(e => e.LeaseUntilUtc, now.AddSeconds(config.TimeoutSeconds + 60)).SetProperty(e => e.Intentos, e => e.Intentos + 1), cancellationToken);
            if (claimed == 0) continue;
            var item = await context.OutboxEvents.AsNoTracking().SingleAsync(e => e.EventId == id, cancellationToken);
            var success = false;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(config.TimeoutSeconds));
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, config.Url);
                request.Content = new StringContent(item.PayloadJson, Encoding.UTF8, "application/json");
                request.Headers.Add("X-Webhook-Id", item.EventId.ToString());
                request.Headers.Add("X-Webhook-Event", item.EventType);
                request.Headers.Add("X-Webhook-Attempt", item.Intentos.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (!string.IsNullOrWhiteSpace(config.SigningKey)) request.Headers.Add("X-Webhook-Signature", Sign(item.PayloadJson, config.SigningKey));
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                success = response.IsSuccessStatusCode;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception error) when (error is HttpRequestException or OperationCanceledException) { /* Retry metadata only; no receiver body, URL or secrets in logs. */ }
            var completed = DateTime.UtcNow;
            var state = success ? "Enviado" : item.Intentos >= config.MaxAttempts ? "Agotado" : "Pendiente";
            var next = completed.AddSeconds(Math.Min(300, 5 * Math.Pow(2, Math.Min(10, item.Intentos - 1))));
            await context.OutboxEvents.Where(e => e.EventId == id && e.LeaseId == lease)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.EstadoEnvio, state).SetProperty(e => e.LeaseId, (Guid?)null)
                    .SetProperty(e => e.LeaseUntilUtc, (DateTime?)null).SetProperty(e => e.SentAtUtc, success ? completed : (DateTime?)null)
                    .SetProperty(e => e.ProximoIntentoUtc, next), cancellationToken);
            if (success) delivered++;
        }
        // A worker may have stopped during its last allowed attempt. Make that state explicit.
        now = DateTime.UtcNow;
        await context.OutboxEvents.Where(e => e.Intentos >= config.MaxAttempts && e.EstadoEnvio == "EnProceso" && e.LeaseUntilUtc <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.EstadoEnvio, "Agotado").SetProperty(e => e.LeaseId, (Guid?)null).SetProperty(e => e.LeaseUntilUtc, (DateTime?)null), cancellationToken);
        return delivered;
    }
}
