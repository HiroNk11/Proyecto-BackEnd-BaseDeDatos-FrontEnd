using System.ComponentModel.DataAnnotations;

namespace ComercioPedidos.Application.DTO;

public sealed class CreateOrderDraftRequest
{
    [Required(ErrorMessage = "Ingresá el texto del pedido.")]
    [StringLength(4000, MinimumLength = 3, ErrorMessage = "El texto debe tener entre 3 y 4000 caracteres.")]
    public string Texto { get; set; } = string.Empty;
    [Range(1, int.MaxValue)] public int ClienteId { get; set; }
}

public sealed class DraftCandidateDto
{
    public int ProductoId { get; set; }
    public string NombreProducto { get; set; } = string.Empty;
    public decimal PrecioUnitario { get; set; }
    public int StockDisponible { get; set; }
}

public sealed class OrderDraftItemDto
{
    public string TextoOriginal { get; set; } = string.Empty;
    public int? ProductoId { get; set; }
    public string? NombreProducto { get; set; }
    public int Cantidad { get; set; }
    public int StockDisponible { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
    public string Estado { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = [];
    public List<DraftCandidateDto> Candidatos { get; set; } = [];
}

public sealed class OrderDraftDto
{
    public int ClienteId { get; set; }
    public List<OrderDraftItemDto> ItemsResueltos { get; set; } = [];
    public List<OrderDraftItemDto> ItemsConAdvertencia { get; set; } = [];
    public List<OrderDraftItemDto> ItemsNoReconocidos { get; set; } = [];
    // Includes only resolved, in-stock items. Warnings are excluded until reviewed.
    public decimal TotalEstimado { get; set; }
    public string ParserUtilizado { get; set; } = "fallback";
    public List<string> Warnings { get; set; } = [];
}
