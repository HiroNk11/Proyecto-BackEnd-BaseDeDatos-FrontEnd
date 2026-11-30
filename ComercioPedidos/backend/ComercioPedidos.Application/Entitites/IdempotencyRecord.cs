namespace ComercioPedidos.Application.Entitites;

public sealed class IdempotencyRecord
{
    public long Id { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string UsuarioId { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int? PedidoId { get; set; }
    public string? ResponsePayload { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
