namespace JobFinder.Sources.Abstractions;

/// <summary>
/// Puerto de una fuente de empleo (ADR-002, ADR-007). Cada adaptador concreto vive en
/// <c>JobFinder.Sources</c> y se registra por escaneo de ensamblado.
/// </summary>
public interface IJobSource
{
    /// <summary>Identidad, capacidades y términos de uso de la fuente.</summary>
    SourceDescriptor Descriptor { get; }

    /// <summary>
    /// Busca ofertas. Lo que la fuente no dice queda vacío (SRC-001). Una respuesta rota lanza
    /// <see cref="SourceResponseException"/> (SRC-006); sin cupo, <see cref="SourceRateLimitedException"/>
    /// (SRC-010).
    /// </summary>
    IAsyncEnumerable<JobPosting> SearchAsync(SourceQuery query, CancellationToken cancellationToken);
}
