using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Exceptions;

namespace ComercioPedidos.Application.Rules;

public static class OrderRequestFingerprint
{
    public static void ValidateKey(string? key)
    {
        if (key is not null && !Regex.IsMatch(key, "^[A-Za-z0-9._:-]{1,128}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
            throw new ReglaNegocioException("Idempotency-Key debe tener de 1 a 128 caracteres ASCII alfanuméricos, punto, guion, guion bajo o dos puntos.");
    }
    public static string Hash(CrearPedidoDto dto)
    {
        var canonical = JsonSerializer.Serialize(new { dto.ClienteId, Detalles = PedidoRules.NormalizarDetalles(dto).Select(d => new { d.ProductoId, d.Cantidad }) });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
