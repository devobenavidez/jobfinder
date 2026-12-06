namespace JobFinder.Sources.Abstractions;

/// <summary>La fuente respondió algo que no se puede interpretar (SRC-006).</summary>
public sealed class SourceResponseException : Exception
{
    /// <inheritdoc />
    public SourceResponseException() { }

    /// <inheritdoc />
    public SourceResponseException(string message) : base(message) { }

    /// <inheritdoc />
    public SourceResponseException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>Crea la excepción para la fuente <paramref name="sourceId"/>.</summary>
    public SourceResponseException(string sourceId, string detail, Exception? innerException = null)
        : base($"Respuesta inválida de la fuente '{sourceId}': {detail}", innerException)
    {
        SourceId = sourceId;
    }

    /// <summary>Fuente que respondió.</summary>
    public string? SourceId { get; }
}

/// <summary>Se alcanzó el límite de llamadas de la fuente; la llamada no se hizo (SRC-010).</summary>
public sealed class SourceRateLimitedException : Exception
{
    /// <inheritdoc />
    public SourceRateLimitedException() { }

    /// <inheritdoc />
    public SourceRateLimitedException(string message) : base(message) { }

    /// <inheritdoc />
    public SourceRateLimitedException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>Crea la excepción para la fuente <paramref name="sourceId"/>.</summary>
    public SourceRateLimitedException(string sourceId, TimeSpan retryAfter)
        : base($"Límite de llamadas alcanzado para la fuente '{sourceId}'; se libera en {retryAfter:g}.")
    {
        SourceId = sourceId;
        RetryAfter = retryAfter;
    }

    /// <summary>Fuente limitada.</summary>
    public string? SourceId { get; }

    /// <summary>Tiempo hasta que se libera cupo.</summary>
    public TimeSpan RetryAfter { get; }
}
