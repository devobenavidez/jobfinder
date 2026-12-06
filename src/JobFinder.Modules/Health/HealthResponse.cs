using System.Text.Json.Serialization;

namespace JobFinder.Modules.Health;

/// <summary>Estado de la API y de sus dependencias.</summary>
/// <param name="Status">Estado global: el peor de sus componentes.</param>
/// <param name="Database">Estado de la conexión a PostgreSQL.</param>
public sealed record HealthResponse(HealthState Status, HealthState Database);

[JsonConverter(typeof(JsonStringEnumConverter<HealthState>))]
public enum HealthState
{
    Healthy,
    Degraded,
    Unhealthy,
}
