namespace JobFinder.Persistence.Sources;

/// <summary>Estado del limitador de una fuente (SRC-013, ADR-009): sobrevive a un reinicio.</summary>
public sealed class SourceRateLimit
{
    public string SourceId { get; set; } = string.Empty;

    public DateTimeOffset? WindowStart { get; set; }

    public int Used { get; set; }

    public DateTimeOffset? BlockedUntil { get; set; }
}
