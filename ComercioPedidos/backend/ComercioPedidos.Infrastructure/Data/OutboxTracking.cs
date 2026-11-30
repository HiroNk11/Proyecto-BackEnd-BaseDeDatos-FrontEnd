using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enums;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ComercioPedidos.Infrastructure.Data;

public static class OutboxFactory
{
    public static OutboxEvent Create(string type, object payload)
    {
        var item = new OutboxEvent { EventType = type };
        item.PayloadJson = JsonSerializer.Serialize(new { item.EventId, item.EventType, item.FechaUtc, Data = payload }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return item;
    }
    public static OutboxEvent LowStock(Producto product, int previous) => Create("StockBajoDetectado", new { productoId = product.Id, stockAnterior = previous, stockNuevo = product.Stock, stockMinimo = product.StockMinimo });
}

public partial class ComercioPedidosDbContext
{
    private readonly HashSet<string> preparedEvents = [];
    private void PrepareOutboxEvents()
    {
        foreach (var entry in ChangeTracker.Entries<Producto>().Where(e => e.State == EntityState.Modified).ToArray())
        {
            var p = entry.Entity;
            var wasLow = entry.OriginalValues.GetValue<bool>(nameof(Producto.Activo)) && entry.OriginalValues.GetValue<int>(nameof(Producto.Stock)) <= entry.OriginalValues.GetValue<int>(nameof(Producto.StockMinimo));
            if (!wasLow && p.Activo && p.Stock <= p.StockMinimo && preparedEvents.Add($"stock:{p.Id}:{entry.OriginalValues.GetValue<Guid>(nameof(Producto.Version))}"))
                OutboxEvents.Add(OutboxFactory.LowStock(p, entry.OriginalValues.GetValue<int>(nameof(Producto.Stock))));
        }
        foreach (var entry in ChangeTracker.Entries<Pedido>().Where(e => e.State == EntityState.Modified).ToArray())
        {
            var p = entry.Entity;
            if (entry.OriginalValues.GetValue<EstadoPedido>(nameof(Pedido.Estado)) != EstadoPedido.Confirmado && p.Estado == EstadoPedido.Confirmado && preparedEvents.Add($"order:{p.Id}:{entry.OriginalValues.GetValue<Guid>(nameof(Pedido.Version))}"))
                OutboxEvents.Add(OutboxFactory.Create("PedidoConfirmado", new { pedidoId = p.Id, clienteId = p.ClienteId, total = p.Total, estado = p.Estado.ToString() }));
        }
    }
}
