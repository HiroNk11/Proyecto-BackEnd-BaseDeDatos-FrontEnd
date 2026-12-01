using ComercioPedidos.API.Security;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace ComercioPedidos.API.Controllers;

[ApiController]
[Route("api/pedidos/{id:int}")]
[Authorize(Policy = Policies.Orders)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PagosController(IPagoService service, IPedidoService orders) : ControllerBase
{
    private async Task<IActionResult?> Access(int id) { var order = await orders.ObtenerPedidoPorIdAsync(id); return order is null ? NotFound() : !Policies.Owns(User, order.ClienteId) ? Forbid() : null; }
    [HttpPost("preferencia-pago")]
    public async Task<IActionResult> Preference(int id, CancellationToken ct) => await Access(id) is { } denied ? denied : Ok(await service.CrearPreferenciaAsync(id, ct));
    [HttpGet("pago")]
    public async Task<IActionResult> Status(int id, CancellationToken ct) => await Access(id) is { } denied ? denied : Ok(await service.EstadoAsync(id, ct));
    [HttpPost("simular-pago")]
    [EnableRateLimiting("payment-simulation")]
    public async Task<IActionResult> Simulate(int id, CancellationToken ct) { if (await Access(id) is { } denied) return denied; await service.SimularAsync(id, ct); return Ok(await service.EstadoAsync(id, ct)); }
    [HttpGet("comprobante")]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct) { if (await Access(id) is { } denied) return denied; var file = await service.ComprobanteAsync(id, ct); return File(file.Contenido, "application/pdf", file.Nombre); }
}
[ApiController]
[Route("api/webhooks/mercadopago")]
[AllowAnonymous]
[EnableRateLimiting("payment-webhook")]
public sealed class MercadoPagoWebhookController(IPagoService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        // The signed resource ID is the official data.id query parameter, never the frontend/body status.
        await service.ProcesarWebhookAsync(Request.Query["data.id"].ToString(), Request.Headers["x-request-id"].ToString(), Request.Headers["x-signature"].ToString(), ct); return Ok();
    }
}
