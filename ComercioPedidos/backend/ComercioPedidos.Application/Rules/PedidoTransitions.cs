using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enums;
namespace ComercioPedidos.Application.Rules;

public static class PedidoTransitions
{
    public static void Cambiar(Pedido pedido, EstadoPedido destino, string actor, DateTime fechaUtc)
    {
        PedidoRules.ValidarTransicion(pedido.Estado, destino);
        pedido.Historial.Add(new() { EstadoAnterior = pedido.Estado, EstadoNuevo = destino, UsuarioId = actor, FechaUtc = fechaUtc });
        pedido.Estado = destino;
    }
}
