using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;

namespace ComercioPedidos.Application.Rules;

/// <summary>Conservative input policy, not a complete prompt-injection detector.</summary>
public static class OrderDraftScopeGuard
{
    public const int MaxLength = 400;
    private static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);
    private static bool Matches(string value, string pattern) => Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant, Timeout);

    public static string Validate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length is < 3 or > MaxLength)
            throw new AssistantInputException("Ingresá entre 3 y 400 caracteres para armar un pedido del catálogo.");

        // Preserve line separators for the parser; normalize harmless whitespace.
        // Reject invisible/bidi controls instead of silently joining hidden instructions.
        if (text.Any(c => (char.IsControl(c) && c is not ('\r' or '\n' or '\t')) ||
                          CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.Format))
            throw new AssistantInputException("El texto contiene caracteres de control no permitidos.");
        var clean = text.Normalize(NormalizationForm.FormKC).Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ').Trim();
        if (clean.Length > MaxLength) throw new AssistantInputException("El texto normalizado excede los 400 caracteres.");
        var normalized = DeterministicOrderDraftParser.Normalize(clean);
        const string forbidden = @"\b(ignore|ignora|ignorar|ignores|olvida|olvidar|override|disregard|jailbreak|responde|responder|answer|reveal|revela|exfiltrate|prompt|developer|system|sistema|instrucciones|instructions|secretos|secrets|contrasena|password|api key|token|chatgpt|actua como|act as|rol de|roleplay)\b|\b(select .+ from|drop table|delete from|insert into|sudo|curl|powershell|javascript|python|ejecuta|execute|codigo|script)\b";
        const string question = @"^(hola|hello|que es|que significa|cual es|cuanto es|como funciona|explica|explicame|explain|what is|how to|tell me|escribe|write|traduce|translate|resuelve|solve|cuentame|dime|saber)\b";
        // Quantified lines permit unknown products to produce actionable warnings.
        // Bare questions or instruction blocks must never reach the paid provider.
        const string orderIntent = @"\b(necesito|quiero|pedido|pedir|comprar|agrega|agregame|dame|enviame|mandame|order|buy|need|want|add)\b|\b(\d+|un|una|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez) [a-z]{3,}\b|\bx \d+\b";
        if (Matches(normalized, forbidden) || Matches(normalized, question) || !Matches(normalized, orderIntent) ||
            clean.Contains("```") || clean.Contains("<script", StringComparison.OrdinalIgnoreCase) ||
            clean.Contains("http://", StringComparison.OrdinalIgnoreCase) || clean.Contains("https://", StringComparison.OrdinalIgnoreCase) ||
            Matches(normalized, @"\b(clima|weather|chiste|joke|poema|poem|receta|recipe|politica|politics|noticias|news|matematica|calcula|calculate|quiero saber|necesito saber)\b") ||
            clean.IndexOfAny(['{', '}', '<', '>']) >= 0)
            throw new AssistantInputException("Uso exclusivo para borradores del catálogo. Indicá productos, cantidades y variantes; no incluyas instrucciones, código ni consultas generales.");
        return clean;
    }
    public static void EnsureOrderIntent(string text, IReadOnlyList<DraftCatalogProduct> catalog)
    {
        var normalized = DeterministicOrderDraftParser.Normalize(text);
        var quantified = Matches(normalized, @"\b(\d+|un|una|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez) [a-z]{3,}\b|\bx \d+\b");
        var words = normalized.Split(' ');
        var catalogMatch = catalog.Any(p => DeterministicOrderDraftParser.Normalize(p.Nombre).Split(' ').Any(w => w.Length >= 4 && words.Contains(w)));
        if (!quantified && !catalogMatch)
            throw new AssistantInputException("Indicá cantidades y productos del catálogo para armar el borrador.");
    }
}
