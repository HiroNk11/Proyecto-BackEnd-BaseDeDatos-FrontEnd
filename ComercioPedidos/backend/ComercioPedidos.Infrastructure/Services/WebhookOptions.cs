namespace ComercioPedidos.Infrastructure.Services;

public sealed class WebhookOptions
{
    public bool Enabled { get; set; }
    public string Url { get; set; } = string.Empty;
    public string SigningKey { get; set; } = string.Empty;
    public bool AllowLocalHttp { get; set; }
    public int TimeoutSeconds { get; set; } = 10;
    public int MaxAttempts { get; set; } = 8;
    public int PollSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 10;

    public bool IsValid(bool development) => TimeoutSeconds is >= 1 and <= 30 && MaxAttempts is >= 1 and <= 20 && PollSeconds is >= 1 and <= 300 && BatchSize is >= 1 and <= 100 &&
        (!Enabled || Uri.TryCreate(Url, UriKind.Absolute, out var uri) && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 &&
        (uri.Scheme == "https" || development && AllowLocalHttp && uri.Scheme == "http" && uri.IsLoopback));
}
