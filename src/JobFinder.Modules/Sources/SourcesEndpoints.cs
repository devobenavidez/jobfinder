using JobFinder.Sources.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JobFinder.Modules.Sources;

/// <summary>Fuentes registradas, leídas de sus descriptores (Modules solo conoce el contrato).</summary>
internal static class SourcesEndpoints
{
    public static Ok<List<SourceInfo>> List(IEnumerable<IJobSource> sources) =>
        TypedResults.Ok(sources
            .Select(s => s.Descriptor)
            .OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(d => new SourceInfo(
                d.Id,
                d.DisplayName,
                [.. Enum.GetValues<SourceCapabilities>().Where(c => c != SourceCapabilities.None && d.Capabilities.HasFlag(c)).Select(c => c.ToString())],
                d.Attribution?.Text,
                d.Attribution?.Url))
            .ToList());
}
