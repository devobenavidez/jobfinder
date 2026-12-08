namespace JobFinder.Sources.Abstractions;

/// <summary>
/// Fuente que sabe decir si ofertas ya vistas siguen publicadas (SRC-016, ADR-011). Es opcional: solo
/// la implementa una fuente cuya API lo ofrece, y declara sus términos en
/// <see cref="SourceDescriptor.StatusCheck"/>.
/// </summary>
public interface IJobStatusSource : IJobSource
{
    /// <summary>
    /// Estado de cada id pedido (como máximo <see cref="StatusCheckPolicy.BatchSize"/>). Un id que la
    /// fuente no confirma queda <see cref="PostingStatus.Unknown"/>. Fallas como en la búsqueda:
    /// <see cref="SourceResponseException"/> o <see cref="SourceRateLimitedException"/>.
    /// </summary>
    Task<IReadOnlyDictionary<string, PostingStatus>> GetStatusesAsync(
        IReadOnlyCollection<string> externalIds, CancellationToken cancellationToken);
}

/// <summary>Estado de una oferta según su fuente.</summary>
public enum PostingStatus
{
    /// <summary>La fuente no lo confirma; nunca cierra una oferta.</summary>
    Unknown = 0,
    /// <summary>Publicada y abierta.</summary>
    Open,
    /// <summary>Cerrada, vencida o cubierta.</summary>
    Closed,
}
