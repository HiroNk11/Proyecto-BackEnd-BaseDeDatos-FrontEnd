namespace ComercioPedidos.Application.Exceptions;

public sealed class ReporteInvalidoException(string message) : Exception(message);
