namespace ComercioPedidos.Application.Exceptions;

public sealed class FirmaPagoInvalidaException() : Exception("La notificación no tiene una firma válida.");
public sealed class PasarelaPagoException() : Exception("No se pudo verificar la operación con la pasarela de pagos. Reintentá más tarde.");
