namespace JobFinder.Sources.Abstractions;

/// <summary>
/// Dónde guarda el limitador su estado para que sobreviva a un reinicio (SRC-013, ADR-009).
/// Lo implementa <c>Persistence</c>; si no puede guardar, la llamada a la fuente no sale.
/// </summary>
public interface ISourceRateLimitStore
{
    /// <summary>Estado guardado de todas las fuentes.</summary>
    Task<IReadOnlyList<SourceRateLimitState>> LoadAllAsync(CancellationToken cancellationToken);

    /// <summary>Guarda el estado de una fuente, reemplazando el anterior.</summary>
    Task SaveAsync(SourceRateLimitState state, CancellationToken cancellationToken);
}

/// <summary>Estado del limitador de una fuente.</summary>
/// <param name="SourceId">Id de la fuente.</param>
/// <param name="WindowStart">Inicio de la ventana fija vigente, o <c>null</c> si nunca se llamó.</param>
/// <param name="Used">Llamadas consumidas en esa ventana.</param>
/// <param name="BlockedUntil">Hasta cuándo está bloqueada por un <c>429</c> de la fuente, si lo está.</param>
public sealed record SourceRateLimitState(string SourceId, DateTimeOffset? WindowStart, int Used, DateTimeOffset? BlockedUntil);
