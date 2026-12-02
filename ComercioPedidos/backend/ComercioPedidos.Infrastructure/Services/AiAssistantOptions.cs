namespace ComercioPedidos.Infrastructure.Services;

public sealed class AiAssistantOptions
{
    public bool EnableExternalProvider { get; set; }
    public string Mode { get; set; } = "Preview";
    public string Provider { get; set; } = "OpenAI";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4.1-mini";
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public int TimeoutSeconds { get; set; } = 20;
    public bool IsValid() => (Mode is "Disabled" or "Preview" or "Enabled") && (Provider is "OpenAI" or "Fallback") && TimeoutSeconds is >= 1 and <= 60 &&
        !string.IsNullOrWhiteSpace(Model) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
}
