using System.Diagnostics;

namespace ComercioPedidos.API.Operations;

public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string Header = "X-Correlation-ID";
    public static string Get(HttpContext context) => context.Items[Header] as string ?? context.TraceIdentifier;

    public async Task InvokeAsync(HttpContext context)
    {
        var values = context.Request.Headers[Header];
        var candidate = values.Count == 1 ? values[0] : null;
        var id = candidate is { Length: > 0 and <= 64 } && candidate.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')
            ? candidate : Guid.NewGuid().ToString("N");
        context.Items[Header] = id;
        context.Response.OnStarting(() => { context.Response.Headers[Header] = id; return Task.CompletedTask; });
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id });
        var started = Stopwatch.GetTimestamp();
        try { await next(context); }
        finally
        {
            // Endpoint names are application metadata: no query strings, tokens, bodies or arbitrary paths.
            logger.LogInformation("HTTP {Method} {Endpoint} returned {StatusCode} in {ElapsedMs:F1} ms",
                context.Request.Method, context.GetEndpoint()?.DisplayName ?? "unmatched", context.Response.StatusCode,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
}
