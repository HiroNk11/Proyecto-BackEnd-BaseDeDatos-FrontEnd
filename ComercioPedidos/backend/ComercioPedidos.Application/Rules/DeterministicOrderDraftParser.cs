using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;

namespace ComercioPedidos.Application.Rules;

public sealed class DeterministicOrderDraftParser : IOrderDraftParser
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(150);
    private static readonly Dictionary<string, string> Canonical = new(StringComparer.Ordinal)
    {
        ["remeras"] = "remera",
        ["buzos"] = "buzo",
        ["camperas"] = "campera",
        ["pantalones"] = "pantalon",
        ["camisas"] = "camisa",
        ["gorras"] = "gorra",
        ["jeans"] = "jean",
        ["negras"] = "negro",
        ["negra"] = "negro",
        ["negros"] = "negro",
        ["blancas"] = "blanco",
        ["blanca"] = "blanco",
        ["blancos"] = "blanco",
        ["grises"] = "gris",
        ["azules"] = "azul",
        ["rojas"] = "rojo",
        ["roja"] = "rojo",
        ["rojos"] = "rojo",
        ["verdes"] = "verde",
        ["amarillas"] = "amarillo",
        ["amarilla"] = "amarillo",
        ["amarillos"] = "amarillo"
    };
    private static readonly HashSet<string> Colors = ["negro", "blanco", "gris", "azul", "rojo", "verde", "amarillo", "arena", "crudo", "oliva", "indigo", "rosa", "beige"];
    private static readonly HashSet<string> Ignore = ["necesito", "quiero", "pedido", "agrega", "agregame", "dame", "por", "favor", "de", "del", "la", "el", "los", "las", "unidades", "unidad", "talle", "talla", "color", "para", "me", "mandas", "con"];
    public static string Normalize(string text)
    {
        var clean = new string(text.ToLowerInvariant().Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var tokens = Regex.Matches(clean, "[a-z0-9]+", RegexOptions.CultureInvariant, RegexTimeout).Select(m => Canonical.GetValueOrDefault(m.Value, m.Value));
        return string.Join(' ', tokens);
    }
    public static string Variants(string text)
    {
        var tokens = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', tokens.Where(t => Colors.Contains(t) || t is "xxs" or "xs" or "s" or "m" or "l" or "xl" or "xxl" || int.TryParse(t, out var size) && size is >= 28 and <= 60).Distinct());
    }
    public Task<ParsedOrderDraft> ParseAsync(string texto, IReadOnlyList<DraftCatalogProduct> catalog, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var segments = Regex.Split(texto, @"[,;\n]+|\s+y\s+(?=(?:\d|un\b|una\b|uno\b|dos\b|tres\b|cuatro\b|cinco\b|seis\b|siete\b|ocho\b|nueve\b|diez\b))", RegexOptions.IgnoreCase, RegexTimeout).Where(s => !string.IsNullOrWhiteSpace(s)).ToArray();
        if (segments.Length > 100) throw new ReglaNegocioException("El asistente admite hasta 100 ítems por borrador.");
        var lines = new List<ParsedDraftLine>();
        var numberWords = new Dictionary<string, int> { ["un"] = 1, ["una"] = 1, ["uno"] = 1, ["dos"] = 2, ["tres"] = 3, ["cuatro"] = 4, ["cinco"] = 5, ["seis"] = 6, ["siete"] = 7, ["ocho"] = 8, ["nueve"] = 9, ["diez"] = 10 };
        foreach (var raw in segments)
        {
            var normalized = Normalize(raw);
            var quantityMatch = Regex.Match(raw.Trim(), @"^(?:(?:necesito|quiero|agrega|agregame|dame|por favor)\s+)*(-?\d+|un|una|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez)\s+(?:x\s+)?(.+)$", RegexOptions.IgnoreCase, RegexTimeout);
            var quantity = 1;
            if (quantityMatch.Success)
            {
                var value = quantityMatch.Groups[1].Value.ToLowerInvariant();
                quantity = numberWords.TryGetValue(value, out var amount) ? amount : int.TryParse(value, out var integer) ? integer : 0;
                normalized = Normalize(quantityMatch.Groups[2].Value);
            }
            var suffix = Regex.Match(normalized, @"\s+x\s*(\d+)$", RegexOptions.CultureInvariant, RegexTimeout);
            if (suffix.Success) { quantity = int.TryParse(suffix.Groups[1].Value, out var amount) ? amount : 0; normalized = normalized[..suffix.Index]; }
            var query = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => !Ignore.Contains(t)).ToArray();
            var variants = query.Where(t => Colors.Contains(t) || t is "xs" or "s" or "m" or "l" or "xl" or "xxl" || int.TryParse(t, out var size) && size is >= 28 and <= 60).ToArray();
            var candidates = catalog.Select(p => new { Product = p, Tokens = Normalize(p.Nombre + " " + p.Variantes).Split(' ', StringSplitOptions.RemoveEmptyEntries) })
                .Where(p => variants.All(v => p.Tokens.Contains(v)))
                .Select(p => new { p.Product.Id, Score = query.Length == 0 ? 0 : query.Average(t => p.Tokens.Contains(t) ? 1d : p.Tokens.Any(v => Near(t, v)) ? .8 : 0) })
                .Where(p => p.Score >= .72).OrderByDescending(p => p.Score).ThenBy(p => p.Id).ToArray();
            var ids = candidates.Where(p => p.Score >= (candidates.FirstOrDefault()?.Score ?? 1) - .12).Take(5).Select(p => p.Id).ToArray();
            lines.Add(new(raw.Trim(), quantity, ids.Length == 1 ? ids[0] : null, ids));
        }
        return Task.FromResult(new ParsedOrderDraft(lines, "fallback", []));
    }
    private static bool Near(string a, string b)
    {
        if (a.Length < 5 || b.Length < 5 || Math.Abs(a.Length - b.Length) > 1) return false;
        var previous = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++) { var row = new int[b.Length + 1]; row[0] = i; for (var j = 1; j <= b.Length; j++) row[j] = Math.Min(Math.Min(row[j - 1] + 1, previous[j] + 1), previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); previous = row; }
        return previous[b.Length] <= 1;
    }
}
