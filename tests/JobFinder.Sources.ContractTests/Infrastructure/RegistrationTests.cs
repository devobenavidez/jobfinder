using System.Text.RegularExpressions;
using JobFinder.Sources.Abstractions;
using JobFinder.Sources.ContractTests.Contract;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Sources.ContractTests.Infrastructure;

public sealed partial class RegistrationTests
{
    [Fact]
    public void SRC_012_sources_are_registered_by_assembly_scan()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"));

        host.Services.GetServices<IJobSource>().Select(s => s.Descriptor.Id)
            .Should().BeEquivalentTo("fake-board", "fake-ats");
    }

    [Fact]
    public void SRC_009_every_source_is_in_catalog()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), null, null, typeof(JobSourceBase).Assembly);
        string catalog = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "sources.md"));
        HashSet<string> catalogued = [.. CatalogRow().Matches(catalog).Select(m => m.Groups["id"].Value)];

        IEnumerable<string> ids = host.Services.GetServices<IJobSource>().Select(s => s.Descriptor.Id);

        catalogued.Should().NotBeEmpty("la tabla de docs/sources.md debe poder leerse");
        ids.Should().AllSatisfy(id => catalogued.Should().Contain(id, $"la fuente '{id}' debe estar en docs/sources.md"));
    }

    [Fact]
    public void SRC_014_cache_policy_matches_catalog()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), null, null, typeof(JobSourceBase).Assembly);
        string catalog = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "sources.md"));
        int start = catalog.IndexOf("## Caché", StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0, "docs/sources.md declara el caché de cada fuente (ADR-009)");
        int end = catalog.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        string section = end < 0 ? catalog[start..] : catalog[start..end];
        Dictionary<string, (string FreshFor, string MaxAge)> declared = CacheRow().Matches(section)
            .ToDictionary(m => m.Groups["id"].Value, m => (m.Groups["fresh"].Value, m.Groups["max"].Value));

        host.Services.GetServices<IJobSource>().Should().AllSatisfy(source =>
        {
            SourceDescriptor d = source.Descriptor;
            declared.Should().ContainKey(d.Id, $"la fuente '{d.Id}' debe declarar su caché en docs/sources.md");
            declared[d.Id].Should().Be((Hours(d.Cache.FreshFor), d.Cache.MaxAge is { } max ? Hours(max) : "—"),
                $"el caché de '{d.Id}' en el código y en docs/sources.md deben coincidir");
        });

        static string Hours(TimeSpan value) => $"{value.TotalHours:0.##} h";
    }

    [Fact]
    public void SRC_016_closure_capabilities_match_catalog()
    {
        using var host = new SourceTestHost(new FixtureHandler("fake-board", "ok.json"), null, null, typeof(JobSourceBase).Assembly);
        string catalog = File.ReadAllText(Path.Combine(RepoRoot(), "docs", "sources.md"));
        int start = catalog.IndexOf("## Ofertas cerradas", StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0, "docs/sources.md declara cómo se cierra cada oferta (ADR-011)");
        int end = catalog.IndexOf("\n## ", start + 1, StringComparison.Ordinal);
        string section = end < 0 ? catalog[start..] : catalog[start..end];
        Dictionary<string, (string Status, string Complete)> declared = ClosureRow().Matches(section)
            .ToDictionary(m => m.Groups["id"].Value, m => (m.Groups["status"].Value, m.Groups["complete"].Value));

        host.Services.GetServices<IJobSource>().Should().AllSatisfy(source =>
        {
            SourceDescriptor d = source.Descriptor;
            declared.Should().ContainKey(d.Id, $"la fuente '{d.Id}' debe declarar cómo cierra sus ofertas");
            (declared[d.Id].Status != "—").Should().Be(d.StatusCheck is not null, $"consulta de estado de '{d.Id}'");
            (source is IJobStatusSource).Should().Be(d.StatusCheck is not null, $"'{d.Id}' declara StatusCheck solo si consulta estado");
            declared[d.Id].Complete.StartsWith("Sí", StringComparison.Ordinal).Should().Be(d.ListingIsComplete, $"listado completo de '{d.Id}'");
        });
    }

    [Fact]
    public void SRC_009_source_ids_are_unique()
    {
        using var host = new SourceTestHost(
            new FixtureHandler("fake-board", "ok.json"), null, null, typeof(JobSourceBase).Assembly, typeof(SourceTestHost).Assembly);

        host.Services.GetServices<IJobSource>().Select(s => s.Descriptor.Id)
            .Should().OnlyHaveUniqueItems("el id identifica la fuente en límites, logs y datos guardados");
    }

    [Fact]
    public void SRC_010_sources_cannot_receive_their_own_http_client()
    {
        Type[] forbidden = [typeof(IHttpClientFactory), typeof(HttpClient), typeof(HttpMessageHandler)];
        IEnumerable<Type> sources = new[] { typeof(JobSourceBase).Assembly, typeof(SourceTestHost).Assembly }
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IJobSource).IsAssignableFrom(t));

        sources.Should().AllSatisfy(source => source.GetConstructors()
            .SelectMany(c => c.GetParameters())
            .Select(p => p.ParameterType)
            .Should().NotContain(t => forbidden.Any(f => f.IsAssignableFrom(t)),
                $"{source.Name} debe hacer HTTP solo por la clase base (límite y User-Agent)"));
    }

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "JobFinder.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("No se encontró JobFinder.slnx.");
    }

    [GeneratedRegex(@"^\|\s*`(?<id>[a-z0-9-]+)`\s*\|", RegexOptions.Multiline)]
    private static partial Regex CatalogRow();

    [GeneratedRegex(@"^\|\s*`(?<id>[a-z0-9-]+)`\s*\|\s*(?<fresh>[^|]+?)\s*\|\s*(?<max>[^|]+?)\s*\|", RegexOptions.Multiline)]
    private static partial Regex CacheRow();

    [GeneratedRegex(@"^\|\s*`(?<id>[a-z0-9-]+)`\s*\|[^|]*\|\s*(?<status>[^|]+?)\s*\|\s*(?<complete>[^|]+?)\s*\|", RegexOptions.Multiline)]
    private static partial Regex ClosureRow();
}
