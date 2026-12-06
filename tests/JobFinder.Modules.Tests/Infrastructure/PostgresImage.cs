namespace JobFinder.Modules.Tests.Infrastructure;

/// <summary>Misma etiqueta que docker-compose.yml: los tests corren contra la versión que usa la app.</summary>
internal static class PostgresImage
{
    public const string Tag = "postgres:18.7-alpine";
}
