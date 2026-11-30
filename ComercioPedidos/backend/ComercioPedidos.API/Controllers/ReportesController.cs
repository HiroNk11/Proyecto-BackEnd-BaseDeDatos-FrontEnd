using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ComercioPedidos.API.Controllers;

[ApiController]
[Route("api/reportes")]
[Authorize(Roles = "Admin,Operador")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportesController(IReporteService service) : ControllerBase
{
    [HttpGet("resumen")]
    public async Task<ActionResult<ResumenReporteDto>> Resumen([FromQuery] ReporteFiltroDto filtros, CancellationToken cancellationToken) => Ok(await service.ResumenAsync(filtros, cancellationToken));
    [HttpGet("pedidos/exportar")]
    public async Task<IActionResult> Pedidos([FromQuery] ReporteFiltroDto filtros, CancellationToken cancellationToken, [FromQuery] string formato = "csv") => Archivo(await service.ExportarPedidosAsync(filtros, formato, cancellationToken));
    [HttpGet("movimientos-stock/exportar")]
    public async Task<IActionResult> Movimientos([FromQuery] ReporteFiltroDto filtros, CancellationToken cancellationToken, [FromQuery] string formato = "csv") => Archivo(await service.ExportarMovimientosAsync(filtros, formato, cancellationToken));
    private FileContentResult Archivo(ArchivoReporteDto archivo) => File(archivo.Contenido, archivo.ContentType, archivo.Nombre);
}
