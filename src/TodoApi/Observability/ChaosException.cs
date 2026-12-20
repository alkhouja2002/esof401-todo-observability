namespace TodoApi.Observability;

/// <summary>Thrown on purpose by <see cref="ChaosMiddleware"/>; the exception handler turns it into HTTP 500.</summary>
public sealed class ChaosException(string message) : Exception(message);
