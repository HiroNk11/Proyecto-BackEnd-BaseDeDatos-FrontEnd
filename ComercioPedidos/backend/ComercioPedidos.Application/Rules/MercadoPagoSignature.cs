using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace ComercioPedidos.Application.Rules;

public static class MercadoPagoSignature
{
    public static bool ValidId(string value) => Regex.IsMatch(value, "^[a-zA-Z0-9_-]{1,100}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    public static string Sign(string id, string requestId, string ts, string secret) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"id:{id.ToLowerInvariant()};request-id:{requestId};ts:{ts};")));
    public static bool Verify(string id, string requestId, string signature, string secret)
    {
        if (!ValidId(id) || !ValidId(requestId) || string.IsNullOrWhiteSpace(secret) || signature.Length > 256) return false;
        var parts = signature.Split(',').Select(p => p.Trim().Split('=', 2)).ToArray();
        if (parts.Length != 2 || parts.Any(p => p.Length != 2) || parts.Count(p => p[0] == "ts") != 1 || parts.Count(p => p[0] == "v1") != 1) return false;
        var ts = parts.Single(p => p[0] == "ts")[1]; var hash = parts.Single(p => p[0] == "v1")[1];
        if (!long.TryParse(ts, NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp) || timestamp <= 0 || hash.Length != 64) return false;
        try { return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), Convert.FromHexString(Sign(id, requestId, ts, secret))); } catch (FormatException) { return false; }
    }
}
