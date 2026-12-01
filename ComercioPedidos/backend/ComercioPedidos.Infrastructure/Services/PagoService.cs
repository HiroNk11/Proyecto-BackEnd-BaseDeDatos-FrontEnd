using System.Globalization;
using ComercioPedidos.Application.DTO;
using ComercioPedidos.Application.Entitites;
using ComercioPedidos.Application.Enum;
using ComercioPedidos.Application.Enums;
using ComercioPedidos.Application.Exceptions;
using ComercioPedidos.Application.Rules;
using ComercioPedidos.Application.Services;
using ComercioPedidos.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace ComercioPedidos.Infrastructure.Services;

public sealed class PagoService(ComercioPedidosDbContext db, IPaymentGateway gateway, SimulatedMercadoPagoGateway simulated, PaymentWebhookSecret secret, IOptions<MercadoPagoOptions> options, ReceiptPdfGenerator pdf) : IPagoService
{
    public async Task<PreferenciaPagoDto> CrearPreferenciaAsync(int pedidoId, CancellationToken ct)
    {
        var order = await db.Pedidos.AsNoTracking().Include(p => p.Detalles).ThenInclude(d => d.Producto).SingleOrDefaultAsync(p => p.Id == pedidoId, ct) ?? throw new NotFoundException("El pedido no existe.");
        if (order.Estado != EstadoPedido.Pendiente) throw new ConflictoException("Solo se pueden pagar pedidos pendientes.");
        if (order.Detalles.Count == 0 || order.Detalles.Any(d => d.Producto is null || !d.Producto.Activo || d.Producto.Stock < 0) || order.Total <= 0 || order.Total != order.Detalles.Sum(d => d.Cantidad * d.PrecioUnitario)) throw new ConflictoException("El pedido no tiene ítems o importes válidos para el pago.");
        var reservations = await db.MovimientosStock.AsNoTracking().Where(m => m.PedidoId == pedidoId && m.TipoMovimiento == ClaseMovimientoStock.ReservaPorPedido).GroupBy(m => m.ProductoId).Select(g => new { Id = g.Key, Quantity = g.Sum(m => (long)m.Cantidad) }).ToListAsync(ct);
        if (order.Detalles.GroupBy(d => d.ProductoId).Any(g => reservations.SingleOrDefault(m => m.Id == g.Key)?.Quantity != g.Sum(d => (long)d.Cantidad))) throw new ConflictoException("El pedido no tiene una reserva de stock auditada vigente.");
        var payment = await db.PagosPedidos.AsNoTracking().SingleOrDefaultAsync(p => p.PedidoId == pedidoId, ct);
        if (payment is null)
        {
            payment = new() { PedidoId = pedidoId, Monto = order.Total, ExternalReference = pedidoId.ToString(CultureInfo.InvariantCulture), Simulado = gateway.Simulated }; db.PagosPedidos.Add(payment);
            try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { db.ChangeTracker.Clear(); payment = await db.PagosPedidos.AsNoTracking().SingleOrDefaultAsync(p => p.PedidoId == pedidoId, ct); if (payment is null) throw; }
        }
        if (payment.Simulado != gateway.Simulated || payment.Monto != order.Total) throw new ConflictoException("La configuración o el importe del pago cambió. Requiere revisión del operador.");
        if (payment.PreferenciaId is not null) return Preference(payment);
        var now = DateTime.UtcNow; var version = Guid.NewGuid();
        var claimed = await db.PagosPedidos.Where(p => p.Id == payment.Id && p.PreferenciaId == null && (p.PreferenceLeaseUntilUtc == null || p.PreferenceLeaseUntilUtc < now)).ExecuteUpdateAsync(set => set.SetProperty(p => p.PreferenceLeaseUntilUtc, now.AddMinutes(1)).SetProperty(p => p.Version, version), ct);
        if (claimed == 0) throw new ConflictoException("La preferencia se está generando. Esperá unos segundos y reintentá.");
        db.ChangeTracker.Clear();
        try
        {
            var result = await gateway.CreatePreferenceAsync(new(pedidoId, payment.CorrelationId, order.Detalles.Select(d => new PaymentItem(d.ProductoId, d.Producto!.Nombre, d.Cantidad, d.PrecioUnitario)).ToArray()), ct);
            payment = await db.PagosPedidos.SingleAsync(p => p.Id == payment.Id, ct);
            if (payment.Version != version) throw new ConflictoException("La operación de pago cambió. Actualizá el pedido.");
            payment.PreferenciaId = result.PreferenceId; payment.InitPoint = result.InitPoint; payment.SandboxInitPoint = result.SandboxInitPoint; payment.PreferenceLeaseUntilUtc = null; await db.SaveChangesAsync(ct);
            if (await db.Pedidos.AnyAsync(p => p.Id == pedidoId && p.Estado != EstadoPedido.Pendiente, ct)) throw new ConflictoException("El pedido cambió mientras se generaba el checkout. Actualizá su estado.");
            return result;
        }
        catch
        {
            db.ChangeTracker.Clear(); await db.PagosPedidos.Where(p => p.Id == payment.Id && p.Version == version).ExecuteUpdateAsync(s => s.SetProperty(p => p.PreferenceLeaseUntilUtc, (DateTime?)null), CancellationToken.None); throw;
        }
    }
    private static PreferenciaPagoDto Preference(PagoPedido p) => new(p.PreferenciaId!, p.InitPoint!, p.SandboxInitPoint, p.Simulado ? "simulated" : "real");
    public async Task<EstadoPagoDto> EstadoAsync(int pedidoId, CancellationToken ct)
    {
        var p = await db.PagosPedidos.AsNoTracking().SingleOrDefaultAsync(p => p.PedidoId == pedidoId, ct);
        var total = await db.Pedidos.Where(p => p.Id == pedidoId).Select(p => (decimal?)p.Total).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("El pedido no existe.");
        return new(p?.EstadoPago ?? "Pendiente", (p?.Simulado ?? gateway.Simulated) ? "simulated" : "real", p?.PagoId, p?.Monto ?? total, p?.Moneda ?? "ARS", p?.FechaAcreditacionUtc, p?.MetodoPago, p?.RequiereRevision ?? false);
    }
    public async Task ProcesarWebhookAsync(string dataId, string requestId, string signature, CancellationToken ct)
    {
        if (!MercadoPagoSignature.Verify(dataId, requestId, signature, secret.Value))
        {
            await Rechazo(dataId, requestId, "FirmaInvalida", ct); throw new FirmaPagoInvalidaException();
        }
        dataId = dataId.ToLowerInvariant();
        var verified = await gateway.GetPaymentAsync(dataId, ct);
        var states = new Dictionary<string, string> { { "approved", "Aprobado" }, { "pending", "Pendiente" }, { "in_process", "Pendiente" }, { "authorized", "Pendiente" }, { "in_mediation", "Pendiente" }, { "rejected", "Rechazado" }, { "cancelled", "Cancelado" }, { "refunded", "Reembolsado" }, { "charged_back", "Reembolsado" } };
        if (verified.Id != dataId || !states.ContainsKey(verified.Status) || verified.Currency != "ARS" || !int.TryParse(verified.ExternalReference, NumberStyles.None, CultureInfo.InvariantCulture, out var orderId) || orderId <= 0 || !gateway.Simulated && verified.LiveMode == options.Value.UseSandbox)
        { await Rechazo(dataId, requestId, "DatosProveedorInvalidos", ct); throw new ConflictoException("El pago verificado no corresponde a esta integración."); }
        var key = $"MercadoPago:{(gateway.Simulated ? "simulated" : "real")}:{dataId}:{verified.Status}";
        if (await db.WebhookPagoLogs.AsNoTracking().AnyAsync(l => l.NotificationKey == key, ct)) return;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.WebhookPagoLogs.Add(new() { NotificationKey = key, PaymentId = dataId, Status = verified.Status, PedidoId = orderId, RequestId = requestId, Verificado = true, Simulado = gateway.Simulated, Monto = verified.Amount, Resultado = "Verificado" });
            await db.SaveChangesAsync(ct); // Claim the unique key before taking order/payment read locks.

            var payment = await db.PagosPedidos.SingleOrDefaultAsync(p => p.PedidoId == orderId, ct);
            var order = await db.Pedidos.Include(p => p.Historial).SingleOrDefaultAsync(p => p.Id == orderId, ct);
            if (payment is null || order is null || payment.PreferenciaId is null || payment.CorrelationId != verified.CorrelationId || payment.Simulado != gateway.Simulated || payment.Moneda != verified.Currency || payment.Monto != verified.Amount || order.Total != verified.Amount || payment.ExternalReference != verified.ExternalReference)
                throw new ConflictoException("El pago no coincide con la referencia, moneda o importe del pedido.");
            var anotherApproved = payment.PagoId is not null && payment.PagoId != dataId && (payment.EstadoPago is "Aprobado" or "Reembolsado");
            var preserveApproved = (payment.EstadoPago is "Aprobado" or "Reembolsado") && verified.Status is not ("approved" or "refunded" or "charged_back");
            var review = preserveApproved || anotherApproved || order.Estado == EstadoPedido.Cancelado && verified.Status == "approved" || verified.Status is "refunded" or "charged_back";
            if (!anotherApproved && !preserveApproved)
            {
                payment.PagoId = dataId; payment.EstadoPago = states[verified.Status]; payment.MetodoPago = verified.Method[..Math.Min(100, verified.Method.Length)]; payment.UltimoWebhookId = requestId; payment.RequiereRevision = review;
                if (verified.Status == "approved")
                {
                    payment.FechaAcreditacionUtc = verified.ApprovedAtUtc ?? DateTime.UtcNow;
                    if (order.Estado == EstadoPedido.Pendiente) PedidoTransitions.Cambiar(order, EstadoPedido.Confirmado, "mercadopago:" + dataId, DateTime.UtcNow);
                }
            }
            else payment.RequiereRevision = true;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear(); if (await db.WebhookPagoLogs.AsNoTracking().AnyAsync(l => l.NotificationKey == key, ct)) return; throw;
        }
        catch (ConflictoException)
        {
            db.ChangeTracker.Clear(); await Rechazo(dataId, requestId, "PedidoNoCoincide", ct); throw;
        }
    }
    private async Task Rechazo(string id, string request, string reason, CancellationToken ct)
    {
        db.WebhookPagoLogs.Add(new() { NotificationKey = "rechazo:" + Guid.NewGuid().ToString("N"), PaymentId = MercadoPagoSignature.ValidId(id) ? id : "invalido", RequestId = MercadoPagoSignature.ValidId(request) ? request : "invalido", Status = "Rechazado", Verificado = false, Simulado = gateway.Simulated, Resultado = reason }); await db.SaveChangesAsync(ct);
    }
    public async Task SimularAsync(int pedidoId, CancellationToken ct)
    {
        if (!gateway.Simulated) throw new NotFoundException("La simulación no está disponible en modo real.");
        var current = await db.PagosPedidos.AsNoTracking().SingleOrDefaultAsync(p => p.PedidoId == pedidoId, ct); if (current?.Simulado == true && current.EstadoPago == "Aprobado") return;
        await CrearPreferenciaAsync(pedidoId, ct); db.ChangeTracker.Clear(); var payment = await db.PagosPedidos.AsNoTracking().SingleAsync(p => p.PedidoId == pedidoId, ct);
        var fake = simulated.Approve(payment); var requestId = Guid.NewGuid().ToString("N"); var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        await ProcesarWebhookAsync(fake.Id, requestId, $"ts={ts},v1={MercadoPagoSignature.Sign(fake.Id, requestId, ts, secret.Value)}", ct);
    }
    public async Task<ArchivoComprobante> ComprobanteAsync(int pedidoId, CancellationToken ct)
    {
        var order = await db.Pedidos.AsNoTracking().Include(p => p.Cliente).Include(p => p.Detalles).ThenInclude(d => d.Producto).SingleOrDefaultAsync(p => p.Id == pedidoId, ct) ?? throw new NotFoundException("El pedido no existe.");
        var payment = await db.PagosPedidos.AsNoTracking().SingleOrDefaultAsync(p => p.PedidoId == pedidoId, ct); return pdf.Generate(order, payment);
    }
}
