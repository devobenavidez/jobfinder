using System.Text.Json;
using System.Text.Json.Serialization;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Serialización de los artefactos del agente: convenciones web, enums como texto sin aceptar
/// números y números como números (el esquema que ve el agente dice "integer", no "string o
/// integer"). Las mismas opciones se usan para generar el esquema, validar el <c>result.json</c>
/// que llega y guardar el <c>jsonb</c>.
/// </summary>
public static class AgentJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>Agrega a <paramref name="options"/> lo que el puente al agente necesita.</summary>
    public static void Configure(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.NumberHandling = JsonNumberHandling.Strict;
        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
    }

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
