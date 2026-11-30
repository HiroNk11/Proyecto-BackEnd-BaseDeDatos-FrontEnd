using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using ComercioPedidos.API.Security;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace ComercioPedidos.API.Controllers
{
    [Authorize(Policy = Policies.Orders)]
    [ApiController] // This attribute indicates that the class is an API controller. It enables features like automatic model validation and binding of request data to action parameters.
    [Route("api/[controller]")] // This attribute defines the base route for the controller. The [controller] token will be replaced with the name of the controller, which is "Pedidos" in this case.
    public class PedidosController : ControllerBase
    {
        private readonly IPedidoService _pedidoService;
        private readonly IOrderDraftService _draftService;
        public PedidosController(IPedidoService pedidoService, IOrderDraftService draftService)
        {
            _pedidoService = pedidoService; _draftService = draftService;
        }
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PedidoDto>>> GetPedidos(
         EstadoPedido? estado
        , int? clienteId
        , DateTime? fechaDesde
        , DateTime? fechaHasta
        , int pagina = 1
        , int tamanioPagina = 10)
        {
            if (!Policies.IsStaff(User))
            {
                var ownId = Policies.ClienteId(User);
                if (ownId is null || clienteId.HasValue && clienteId != ownId) return Forbid();
                clienteId = ownId;
            }
            var pedidos = await _pedidoService.ObtenerPedidosAsync(
                estado
                , clienteId
                , fechaDesde
                , fechaHasta
                , pagina
                , tamanioPagina);
            return Ok(pedidos);
        }
        [HttpGet("{id}")]
        public async Task<ActionResult<PedidoDto>> GetPedido(int id)
        {
            var pedido = await _pedidoService.ObtenerPedidoPorIdAsync(id);

            if (pedido == null)
            {
                return NotFound();
            }

            if (!Policies.Owns(User, pedido.ClienteId)) return NotFound();
            return Ok(pedido);
        }
        [HttpPost]
        public async Task<ActionResult<int>> CrearPedido(CrearPedidoDto pedido, [FromHeader(Name = "Idempotency-Key"), RegularExpression("^[A-Za-z0-9._:-]{1,128}$")] string? idempotencyKey = null)
        {
            if (!Policies.Owns(User, pedido.ClienteId)) return Forbid();
            var pedidoId = await _pedidoService.CrearPedidoAsync(pedido, idempotencyKey);

            return CreatedAtAction(
                nameof(GetPedido),
                new { id = pedidoId },
                pedidoId
            );
        }

        [HttpPost("borrador-ia")]
        [EnableRateLimiting("ai-drafts")]
        public async Task<ActionResult<OrderDraftDto>> Borrador(CreateOrderDraftRequest request, CancellationToken cancellationToken)
        {
            if (!Policies.Owns(User, request.ClienteId)) return Forbid();
            return Ok(await _draftService.CreateAsync(request, cancellationToken));
        }
        [HttpPut("{id}/cancelar")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> CancelarPedido(int id)
        {
            if (!Policies.IsStaff(User))
            {
                var actual = await _pedidoService.ObtenerPedidoPorIdAsync(id);
                if (actual is null || !Policies.Owns(User, actual.ClienteId)) return NotFound();
            }
            await _pedidoService.CancelarPedidoAsync(id);

            return NoContent();
        }

        [Authorize(Policy = Policies.Staff)]
        [HttpPut("{id}/confirmar")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> ConfirmarPedido(int id)
        {
            await _pedidoService.ConfirmarPedidoAsync(id);

            return NoContent();
        }

        [Authorize(Policy = Policies.Staff)]
        [HttpPut("{id}/preparar")]
        public async Task<IActionResult> Preparar(int id) { await _pedidoService.PrepararPedidoAsync(id); return NoContent(); }
        [Authorize(Policy = Policies.Staff)]
        [HttpPut("{id}/enviar")]
        public async Task<IActionResult> Enviar(int id) { await _pedidoService.EnviarPedidoAsync(id); return NoContent(); }
        [Authorize(Policy = Policies.Staff)]
        [HttpPut("{id}/entregar")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> EntregarPedido(int id)
        {
            await _pedidoService.EntregarPedidoAsync(id);

            return NoContent();
        }
    }
}
