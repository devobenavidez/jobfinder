using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Jobs;

/// <summary>Plazos por términos de las fuentes (JOB-011, ADR-009).</summary>
public static class SourceTerms
{
    /// <summary>Piso fijo: el plazo más corto que exige hoy una fuente (Get on Board, 24 h).</summary>
    public static readonly TimeSpan UnknownSourceFloor = TimeSpan.FromHours(24);

    /// <summary>
    /// Plazo para lo de una fuente que ya no está registrada: sin saber sus términos se asume lo peor,
    /// el más corto entre las registradas y nunca más de <see cref="UnknownSourceFloor"/>, aunque ya
    /// no quede ninguna fuente con <c>MaxAge</c>.
    /// </summary>
    public static TimeSpan UnknownSourceMaxAge(IEnumerable<SourceDescriptor> registered)
    {
        TimeSpan? strictest = registered.Select(d => d.Cache.MaxAge).Where(m => m is not null).Min();
        return strictest is { } s && s < UnknownSourceFloor ? s : UnknownSourceFloor;
    }

    /// <summary>Antigüedad máxima de una fuente: la que declara, o la de una no registrada si ya no está.</summary>
    public static TimeSpan? MaxAgeOf(IReadOnlyCollection<SourceDescriptor> registered, string sourceId) =>
        registered.FirstOrDefault(d => d.Id == sourceId) is { } descriptor ? descriptor.Cache.MaxAge : UnknownSourceMaxAge(registered);
}
