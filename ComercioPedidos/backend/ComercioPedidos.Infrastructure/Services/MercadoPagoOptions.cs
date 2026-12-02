using System.Security.Cryptography;
using Microsoft.Extensions.Options;
namespace ComercioPedidos.Infrastructure.Services;

public sealed class MercadoPagoOptions
{
    public bool ProductionEnvironment { get; set; } // Overwritten by the API host after configuration binding.
    public bool EnableExternalProvider { get; set; }
    public string AccessToken { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string NotificationUrl { get; set; } = "";
    public string SuccessUrl { get; set; } = "";
    public string FailureUrl { get; set; } = "";
    public string PendingUrl { get; set; } = "";
    public string CollectorId { get; set; } = "";
    public bool UseSandbox { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 15;
    public bool Simulated => !EnableExternalProvider || string.IsNullOrWhiteSpace(AccessToken);
    public bool IsValid(bool production = false) => (production || !AccessToken.StartsWith("APP_USR-", StringComparison.OrdinalIgnoreCase) && (Simulated || UseSandbox)) && TimeoutSeconds is >= 1 and <= 30 && (Simulated || !string.IsNullOrWhiteSpace(WebhookSecret) && long.TryParse(CollectorId, out var collector) && collector > 0 && new[] { NotificationUrl, SuccessUrl, FailureUrl, PendingUrl }.All(Https));
    private static bool Https(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;
}
// One server-side secret for the lifetime of the process in keyless simulation; never returned to clients.
public sealed class PaymentWebhookSecret(IOptions<MercadoPagoOptions> options)
{
    private readonly string ephemeral = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public string Value => string.IsNullOrWhiteSpace(options.Value.WebhookSecret) && options.Value.Simulated ? ephemeral : options.Value.WebhookSecret;
}
