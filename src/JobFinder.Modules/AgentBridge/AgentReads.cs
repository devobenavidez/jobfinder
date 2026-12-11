using System.Text.Json;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence.AgentBridge;

namespace JobFinder.Modules.AgentBridge;

/// <summary>Conversiones entre entidad y DTO + lectura del resultado persistido.</summary>
internal static class AgentReads
{
    public static AgentAnalysisSummary Summary(AgentAnalysis entity)
    {
        MatchVerdict? verdict = null;
        if (entity.ResultJson is { Length: > 0 })
        {
            AgentAnalysisResult? parsed = JsonSerializer.Deserialize<AgentAnalysisResult>(entity.ResultJson, AgentJson.Options);
            verdict = parsed?.Verdict;
        }

        return new AgentAnalysisSummary(
            entity.Id,
            entity.GroupId,
            entity.ProfileId,
            entity.ProfileVersion,
            entity.TemplateVersion,
            entity.PromptSha256,
            entity.Status,
            verdict,
            entity.RejectedReason,
            entity.RequestedAt,
            entity.CompletedAt);
    }

    public static AgentAnalysisResult? Result(AgentAnalysis entity)
    {
        if (entity.ResultJson is null)
        {
            return null;
        }

        return JsonSerializer.Deserialize<AgentAnalysisResult>(entity.ResultJson, AgentJson.Options);
    }

    public static string? PromptTextIfAvailable(AgentAnalysis entity, string promptPath)
    {
        // Solo devolvemos el texto si el archivo sigue en el inbox (Pending). Los procesados se
        // movieron al archivo (AGT-008) y no queremos pagar I/O por cada GET del detalle.
        if (entity.Status != AgentAnalysisStatus.Pending || !File.Exists(promptPath))
        {
            return null;
        }

        try
        {
            return File.ReadAllText(promptPath);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
