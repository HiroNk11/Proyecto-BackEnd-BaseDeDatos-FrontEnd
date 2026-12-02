namespace ComercioPedidos.Application.Exceptions;

public sealed class AssistantInputException(string message) : Exception(message);
public sealed class AssistantDisabledException() : Exception("El módulo de borradores IA está deshabilitado por política de seguridad.");
