using System.Text.Json;
using System.Text.Json.Serialization;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>
/// Serialización de las definiciones: la misma para la API, el <c>jsonb</c> guardado y el JSON Schema
/// (convenciones web, enums como texto sin aceptar números, y números como números: no se aceptan
/// escritos como texto, así el esquema que ve el agente dice "integer" y no "string o integer").
/// </summary>
public static class ProfileJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    /// <summary>Agrega a <paramref name="options"/> lo que la API necesita para estas definiciones.</summary>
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
