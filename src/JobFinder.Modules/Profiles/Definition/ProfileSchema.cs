using System.ComponentModel;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Modules.Profiles.Definition;

/// <summary>
/// JSON Schema de <see cref="ProfileDefinition"/> generado desde el código (ADR-008): el tipo da la
/// forma y aquí se agrega lo que el tipo no expresa — obligatorios, listas cerradas tomadas de
/// <see cref="Regions"/>, <see cref="CountryCodes"/> y los enums, patrones y descripciones para el
/// agente. Se versiona en <c>agent/schemas/profile.v1.schema.json</c>; un test exige que coincidan.
/// </summary>
public static class ProfileSchema
{
    private const string TermPattern = "\\S";
    private static readonly JsonSerializerOptions TextOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // tildes legibles; el archivo no va a HTML
    };

    /// <summary>Esquema de la versión vigente.</summary>
    public static JsonObject Generate()
    {
        var exporter = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Transform,
        };
        JsonObject generated = ProfileJson.Options.GetJsonSchemaAsNode(typeof(ProfileDefinition), exporter).AsObject();

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["$id"] = $"urn:selrole:schema:profile:v{ProfileDefinition.CurrentSchemaVersion}",
            ["title"] = "Perfil de búsqueda de Selrole",
        };
        foreach ((string key, JsonNode? value) in generated.ToList())
        {
            generated.Remove(key);
            schema[key] = value;
        }

        schema["required"] = new JsonArray("schemaVersion", "name", "residenceCountry");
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
        if (type == typeof(WorkMode) || type == typeof(SalaryPeriod))
        {
            // "Unknown" es para lo que la fuente no dice; un perfil no lo acepta.
            schema["enum"] = Strings(schema["enum"]!.AsArray().Select(v => v!.GetValue<string>()).Where(v => v != "Unknown"));
        }

        if (type == typeof(ProfileDefinition) && context.PropertyInfo is null)
        {
            schema["additionalProperties"] = false;
        }

        if (type == typeof(MinSalary))
        {
            // Llega como la propiedad minSalary: el objeto, si viene, va completo.
            schema["additionalProperties"] = false;
            schema["required"] = new JsonArray("amount", "currency", "period");
        }

        if (context.PropertyInfo is { } property)
        {
            Describe(schema, property.AttributeProvider);
            if (property.DeclaringType == typeof(MinSalary))
            {
                Salary(schema, property.Name);
            }
            else if (property.DeclaringType == typeof(ProfileDefinition))
            {
                Definition(schema, property.Name);
            }
        }
        else
        {
            Describe(schema, type);
        }

        return schema;
    }

    private static void Definition(JsonObject schema, string name)
    {
        switch (name)
        {
            case "schemaVersion":
                schema["const"] = ProfileDefinition.CurrentSchemaVersion;
                break;
            case "name":
                schema["minLength"] = 1;
                schema["maxLength"] = ProfileLimits.TextLength;
                schema["pattern"] = TermPattern;
                break;
            case "cvLabel":
                schema["maxLength"] = ProfileLimits.TextLength;
                break;
            case "keywords" or "titleTerms" or "excludedTerms":
                Items(schema)["minLength"] = 1;
                Items(schema)["maxLength"] = ProfileLimits.TextLength;
                Items(schema)["pattern"] = TermPattern;
                break;
            case "languages":
                Items(schema)["pattern"] = ProfileLimits.LanguagePattern;
                break;
            case "residenceCountry":
                schema["enum"] = Strings(CountryCodes.All.Order(StringComparer.Ordinal));
                break;
            case "acceptedRegions":
                Items(schema)["enum"] = Strings(Regions.All.Order(StringComparer.Ordinal));
                break;
            case "sources":
                Items(schema)["pattern"] = ProfileLimits.SourceIdPattern;
                break;
            case "publishedWithinDays":
                schema["minimum"] = 1;
                break;
            case "staleAfterDays":
                schema["minimum"] = 1;
                schema["default"] = 21;
                break;
            default:
                break;
        }
    }

    private static void Salary(JsonObject schema, string name)
    {
        switch (name)
        {
            case "amount":
                schema["exclusiveMinimum"] = 0;
                break;
            case "currency":
                schema["pattern"] = ProfileLimits.CurrencyPattern;
                break;
            default:
                break;
        }
    }

    private static JsonObject Items(JsonObject schema) => schema["items"]!.AsObject();

    private static void Describe(JsonObject schema, ICustomAttributeProvider? provider)
    {
        if (provider?.GetCustomAttributes(typeof(DescriptionAttribute), inherit: false).FirstOrDefault() is DescriptionAttribute description)
        {
            schema["description"] = description.Description;
        }
    }

    private static JsonArray Strings(IEnumerable<string> values) => new([.. values.Select(v => (JsonNode)v)]);
}
