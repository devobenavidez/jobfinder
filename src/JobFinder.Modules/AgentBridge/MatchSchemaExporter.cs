using System.ComponentModel;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// JSON Schema del resultado de encaje generado desde <see cref="AgentAnalysisResult"/>
/// (ADR-008 + ADR-012). El record define la forma; aquí se agrega lo que el tipo no expresa:
/// propiedades obligatorias, <c>additionalProperties: false</c>, patrones y descripciones para
/// el agente. Se versiona en <c>agent/schemas/match.v1.schema.json</c>; un test exige que
/// coincida (AGT-002).
/// </summary>
public static class MatchSchemaExporter
{
    /// <summary>Versión vigente de la plantilla y del esquema.</summary>
    public const string CurrentTemplateVersion = "match.v1";

    private const int ShortTextMax = 500;
    private const int SignalTypeMax = 50;
    private const int TopListMax = 10;
    private const string SignalTypePattern = "^[a-z][a-z0-9-]*$";

    private static readonly JsonSerializerOptions TextOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Esquema de la versión vigente.</summary>
    public static JsonObject Generate()
    {
        var exporter = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Transform,
        };
        JsonObject generated = AgentJson.Options.GetJsonSchemaAsNode(typeof(AgentAnalysisResult), exporter).AsObject();

        var schema = new JsonObject
        {
            // Sin $id intencional: JsonSchema.Net registra en un SchemaRegistry global y dos
            // instancias con el mismo $id chocan. El archivo es local; la identidad viene de su
            // ruta.
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = $"Análisis de encaje de Selrole ({CurrentTemplateVersion})",
        };
        foreach ((string key, JsonNode? value) in generated.ToList())
        {
            generated.Remove(key);
            schema[key] = value;
        }

        return schema;
    }

    /// <summary>Texto del esquema tal como se versiona (indentado, LF, salto final).</summary>
    public static string ToText(JsonObject schema)
    {
        ArgumentNullException.ThrowIfNull(schema);
        return schema.ToJsonString(TextOptions) + "\n";
    }

    private static JsonNode Transform(JsonSchemaExporterContext context, JsonNode node)
    {
        if (node is not JsonObject schema)
        {
            return node;
        }

        Type type = context.TypeInfo.Type;
        if (type == typeof(AgentAnalysisResult) && context.PropertyInfo is null)
        {
            schema["additionalProperties"] = false;
        }
        else if (type == typeof(MatchSignal) && context.PropertyInfo is null)
        {
            schema["additionalProperties"] = false;
        }

        if (context.PropertyInfo is { } property)
        {
            Describe(schema, property.AttributeProvider);
            if (property.DeclaringType == typeof(AgentAnalysisResult))
            {
                Result(schema, property.Name);
            }
            else if (property.DeclaringType == typeof(MatchSignal))
            {
                Signal(schema, property.Name);
            }
        }
        else
        {
            Describe(schema, type);
        }

        return schema;
    }

    private static void Result(JsonObject schema, string name)
    {
        switch (name)
        {
            case "templateVersion":
                schema["const"] = CurrentTemplateVersion;
                break;
            case "strengths" or "gaps":
                schema["maxItems"] = TopListMax;
                JsonObject stringItems = schema["items"]!.AsObject();
                stringItems["minLength"] = 1;
                stringItems["maxLength"] = ShortTextMax;
                break;
            case "signals":
                schema["maxItems"] = TopListMax;
                break;
            default:
                break;
        }
    }

    private static void Signal(JsonObject schema, string name)
    {
        switch (name)
        {
            case "type":
                schema["minLength"] = 1;
                schema["maxLength"] = SignalTypeMax;
                schema["pattern"] = SignalTypePattern;
                break;
            case "message":
                schema["minLength"] = 1;
                schema["maxLength"] = ShortTextMax;
                break;
            default:
                break;
        }
    }

    private static void Describe(JsonObject schema, ICustomAttributeProvider? provider)
    {
        if (provider?.GetCustomAttributes(typeof(DescriptionAttribute), inherit: false).FirstOrDefault() is DescriptionAttribute description)
        {
            schema["description"] = description.Description;
        }
    }
}
