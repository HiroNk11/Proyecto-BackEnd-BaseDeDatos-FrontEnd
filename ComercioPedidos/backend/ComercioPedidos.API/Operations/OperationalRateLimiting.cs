using System.Globalization;
using System.Threading.RateLimiting;
using ComercioPedidos.API.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace ComercioPedidos.API.Operations;

public sealed class OperationalRateLimitOptions
{
    public int AiDraftPermitLimit { get; set; } = 10;
    public int AuthenticationPermitLimit { get; set; } = 30;
    public int WindowSeconds { get; set; } = 60;
    public bool IsValid() => AiDraftPermitLimit is > 0 and <= 10000 && AuthenticationPermitLimit is > 0 and <= 10000 && WindowSeconds is > 0 and <= 3600;
}

public static class OperationalRateLimiting
{
    public static void Configure(RateLimiterOptions options, OperationalRateLimitOptions settings)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var authPath = context.Request.Path.StartsWithSegments("/api/auth");
            var protectedApi = context.Request.Path.StartsWithSegments("/api") && context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null;
            if (!authPath && (!protectedApi || context.User.Identity?.IsAuthenticated == true)) return RateLimitPartition.GetNoLimiter("authenticated-or-public");
            return RateLimitPartition.GetFixedWindowLimiter("auth:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"), _ => Window(settings.AuthenticationPermitLimit, settings.WindowSeconds));
        });
        options.AddPolicy("payment-webhook", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => Window(120, 60)));
        options.AddPolicy("payment-simulation", context => RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirst("sub")?.Value ?? "unknown", _ => Window(20, 60)));
        options.AddPolicy("ai-drafts", context => RateLimitPartition.GetFixedWindowLimiter(context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => Window(settings.AiDraftPermitLimit, settings.WindowSeconds)));
        options.OnRejected = async (context, token) =>
        {
            context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                context.HttpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            await context.HttpContext.Response.WriteAsJsonAsync(ApiProblems.Create(context.HttpContext, 429, "Demasiadas solicitudes. Reintentá luego del intervalo indicado."), options: (System.Text.Json.JsonSerializerOptions?)null, contentType: "application/problem+json", cancellationToken: token);
        };
    }
    private static FixedWindowRateLimiterOptions Window(int permits, int seconds) => new() { PermitLimit = permits, Window = TimeSpan.FromSeconds(seconds), QueueLimit = 0, AutoReplenishment = true };
}
