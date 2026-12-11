using System.Text.Json;
using Json.Schema;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Resultado de validar lo que el agente escribió (AGT-003). Si <see cref="IsValid"/> es
/// <c>true</c>, <see cref="Result"/> tiene el objeto deserializado y <see cref="NormalizedJson"/>
/// el texto re-serializado (lo que se guarda en <c>result_json</c>, para que no haya ambigüedad
/// de formato). Si no, <see cref="Reason"/> trae un motivo legible para dejar en el
/// <c>.error.txt</c> y en la fila.
/// </summary>
public readonly record struct ResultValidation(bool IsValid, string? Reason, AgentAnalysisResult? Result, string? NormalizedJson)
{
    public static ResultValidation Valid(AgentAnalysisResult result, string normalizedJson) => new(true, null, result, normalizedJson);

    public static ResultValidation Invalid(string reason) => new(false, reason, null, null);
}

/// <summary>
/// Valida el <c>.result.json</c> del agente contra <c>match.v1.schema.json</c>: lo que no cumple
/// se rechaza con razón (AGT-002, AGT-003). El mismo validador cubre el camino manual de pegado
/// (AGT-011).
/// </summary>
public sealed class ResultValidator
{
    private readonly JsonSchema _schema;

    public ResultValidator(string schemaPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(schemaPath);
        string schemaText = File.ReadAllText(schemaPath);
        _schema = JsonSchema.FromText(schemaText);
    }

    public ResultValidation Validate(string resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson))
        {
            return ResultValidation.Invalid("El resultado está vacío.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(resultJson);
        }
        catch (JsonException ex)
        {
            return ResultValidation.Invalid("El resultado no es JSON válido: " + ex.Message);
        }

        using (document)
        {
            var options = new EvaluationOptions { OutputFormat = OutputFormat.List };
            EvaluationResults schemaResult = _schema.Evaluate(document.RootElement, options);
            if (!schemaResult.IsValid)
            {
                return ResultValidation.Invalid(FormatSchemaErrors(schemaResult));
            }

            AgentAnalysisResult? parsed;
            try
            {
                parsed = document.Deserialize<AgentAnalysisResult>(AgentJson.Options);
            }
            catch (JsonException ex)
            {
                return ResultValidation.Invalid("El resultado pasó el esquema pero no deserializa: " + ex.Message);
            }

            if (parsed is null)
            {
                return ResultValidation.Invalid("El resultado se deserializó como null.");
            }

            string normalized = JsonSerializer.Serialize(parsed, AgentJson.Options);
            return ResultValidation.Valid(parsed, normalized);
        }
    }

    private static string FormatSchemaErrors(EvaluationResults results)
    {
        List<string> errors = [];
        Collect(results, errors);
        if (errors.Count == 0)
        {
            return "El resultado no pasó el esquema (sin detalle).";
        }

        return string.Join(" · ", errors.Distinct().Take(5));
    }

    private static void Collect(EvaluationResults node, List<string> sink)
    {
        if (node.Errors is { Count: > 0 })
        {
            foreach (KeyValuePair<string, string> error in node.Errors)
            {
                string location = node.InstanceLocation.ToString();
                string path = location.Length > 0 ? location : "/";
                sink.Add($"{path}: {error.Value}");
            }
        }

        if (node.Details is { Count: > 0 })
        {
            foreach (EvaluationResults child in node.Details)
            {
                Collect(child, sink);
            }
        }
    }
}
