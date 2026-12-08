using System.Text.RegularExpressions;
using JobFinder.Sources.Abstractions;

namespace JobFinder.Sources.ContractTests.Contract;

/// <summary>
/// Suite de contrato (docs/architecture.md §2, ADR-007). Cada fuente hereda una clase que apunta a
/// sus fixtures en <c>Fixtures/&lt;source-id&gt;/</c>: <c>ok.json</c> (respuesta real grabada),
/// <c>empty.json</c> y <c>malformed.json</c>.
/// </summary>
public abstract partial class JobSourceContractTests<TSource> where TSource : IJobSource
{
    /// <summary>Id de la fuente y carpeta de sus fixtures.</summary>
    protected abstract string SourceId { get; }

    /// <summary>Ofertas válidas que contiene <c>ok.json</c>: ninguna debe perderse (SRC-008).</summary>
    protected abstract int ExpectedPostingsInOkFixture { get; }

    /// <summary>Si los términos de la fuente exigen atribución (docs/sources.md).</summary>
    protected virtual bool RequiresAttribution => false;

    /// <summary>Consulta usada en la suite (las ATS pasan sus tableros en <c>Settings</c>).</summary>
    protected virtual SourceQuery Query => SourceQuery.Empty;

    [Fact]
    public void SRC_009_descriptor_is_valid()
    {
        using var host = Host("ok.json");
        SourceDescriptor descriptor = host.Source<TSource>().Descriptor;

        descriptor.Id.Should().MatchRegex(KebabCase().ToString()).And.Be(SourceId);
        descriptor.DisplayName.Should().NotBeNullOrWhiteSpace();
        descriptor.RateLimit.Should().NotBeNull();
        descriptor.RateLimit.Permits.Should().BePositive();
        descriptor.RateLimit.Window.Should().BePositive();
        if (RequiresAttribution)
        {
            descriptor.Attribution.Should().NotBeNull("los términos de la fuente exigen atribución");
            descriptor.Attribution!.Text.Should().NotBeNullOrWhiteSpace();
            descriptor.Attribution.Url.Scheme.Should().Be(Uri.UriSchemeHttps);
        }
    }

    [Fact]
    public void SRC_014_every_source_declares_cache_policy()
    {
        using var host = Host("ok.json");
        CachePolicy cache = host.Source<TSource>().Descriptor.Cache;

        cache.Should().NotBeNull("cada fuente decide cuánto se reusa su respuesta (ADR-009)");
        cache.FreshFor.Should().BePositive();
        if (cache.MaxAge is { } maxAge)
        {
            cache.FreshFor.Should().BeLessThanOrEqualTo(maxAge, "no se reusa sin llamar más de lo que permiten los términos");
        }
    }

    [Fact]
    public void SRC_016_status_policy_matches_the_capability()
    {
        using var host = Host("ok.json");
        TSource source = host.Source<TSource>();
        StatusCheckPolicy? policy = source.Descriptor.StatusCheck;

        if (source is IJobStatusSource)
        {
            policy.Should().NotBeNull("quien consulta estado declara sus términos (ADR-011)");
            policy!.BatchSize.Should().BePositive();
            policy.RateLimit.Permits.Should().BePositive();
            policy.RateLimit.Window.Should().BePositive();
        }
        else
        {
            policy.Should().BeNull("sin consulta de estado no hay términos que declarar");
        }
    }

    [Fact]
    public async Task SRC_015_expiry_is_never_before_publication()
    {
        List<JobPosting> postings = await SearchAsync("ok.json");

        postings.Where(p => p.ExpiresAt is not null && p.PublishedAt is not null)
            .Should().AllSatisfy(p => p.ExpiresAt.Should().BeOnOrAfter(p.PublishedAt!.Value));
    }

    [Fact]
    public async Task SRC_008_valid_fixture_loses_no_postings()
    {
        List<JobPosting> postings = await SearchAsync("ok.json");

        postings.Should().HaveCount(ExpectedPostingsInOkFixture, "una oferta real válida no debe descartarse");
    }

    // SRC-002, SRC-003 y SRC-004 se comprueban sobre lo que entrega el adaptador ANTES de la
    // validación de la base: la base descarta o limpia, así que mirar la salida final no prueba nada.

    [Fact]
    public async Task SRC_002_apply_url_is_absolute_https()
    {
        List<JobPosting> postings = await MapOnlyAsync("ok.json");

        postings.Should().NotBeEmpty();
        postings.Should().AllSatisfy(p =>
        {
            p.ApplyUrl.Should().NotBeNull();
            p.ApplyUrl.IsAbsoluteUri.Should().BeTrue();
            p.ApplyUrl.Scheme.Should().Be(Uri.UriSchemeHttps);
        });
    }

    [Fact]
    public async Task SRC_003_required_fields_present_and_external_id_unique()
    {
        List<JobPosting> postings = await MapOnlyAsync("ok.json");

        postings.Should().NotBeEmpty().And.NotContainNulls();
        postings.Should().AllSatisfy(p =>
        {
            p.SourceId.Should().Be(SourceId);
            p.ExternalId.Should().NotBeNullOrWhiteSpace();
            p.Title.Should().NotBeNullOrWhiteSpace();
            p.Company.Should().NotBeNullOrWhiteSpace();
        });
        postings.Select(p => p.ExternalId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task SRC_004_countries_are_iso_alpha2_and_regions_in_vocabulary()
    {
        List<JobPosting> postings = await MapOnlyAsync("ok.json");

        postings.SelectMany(p => p.AllowedCountries ?? [])
            .Should().AllSatisfy(c => CountryCodes.IsValid(c.Trim().ToUpperInvariant()).Should().BeTrue($"'{c}' debe ser ISO alfa-2"));
        postings.SelectMany(p => p.AllowedRegions ?? [])
            .Should().AllSatisfy(r => Regions.IsKnown(r.Trim().ToUpperInvariant()).Should().BeTrue($"'{r}' debe estar en el vocabulario"));
    }

    [Fact]
    public async Task SRC_005_description_has_no_html()
    {
        List<JobPosting> postings = await SearchAsync("ok.json");
        Dictionary<string, string> raw = (await MapOnlyAsync("ok.json"))
            .Where(p => p is not null && !string.IsNullOrWhiteSpace(p.ExternalId))
            .GroupBy(p => p.ExternalId.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().DescriptionText, StringComparer.Ordinal);

        postings.Should().AllSatisfy(p =>
            Markup.Remains(p.DescriptionText, raw.GetValueOrDefault(p.ExternalId)).Should().BeFalse($"quedó HTML sin convertir en {p.ExternalId}"));
    }

    [Fact]
    public async Task SRC_006_empty_response_yields_no_postings()
    {
        List<JobPosting> postings = await SearchAsync("empty.json");

        postings.Should().BeEmpty();
    }

    [Fact]
    public async Task SRC_006_malformed_response_throws_source_response_exception()
    {
        Func<Task> search = () => SearchAsync("malformed.json");

        (await search.Should().ThrowAsync<SourceResponseException>()).Which.SourceId.Should().Be(SourceId);
    }

    [Fact]
    public async Task SRC_007_cancellation_stops_enumeration()
    {
        using var host = Host("ok.json");
        TSource source = host.Source<TSource>();

        using (var cancelled = new CancellationTokenSource())
        {
            await cancelled.CancelAsync();
            Func<Task> beforeStart = () => SourceTestHost.CollectAsync(source, Query, cancelled.Token);
            await beforeStart.Should().ThrowAsync<OperationCanceledException>();
            host.Handler.Calls.Should().Be(0, "una búsqueda cancelada no llama a la fuente");
        }

        using var midway = new CancellationTokenSource();
        Func<Task> afterFirst = async () =>
        {
            await foreach (JobPosting _ in source.SearchAsync(Query, midway.Token))
            {
                await midway.CancelAsync();
            }
        };
        await afterFirst.Should().ThrowAsync<OperationCanceledException>();
    }

    // Registra el ensamblado de la fuente: el de tests para las falsas, JobFinder.Sources para las reales.
    private protected SourceTestHost Host(string fixture) => new(new FixtureHandler(SourceId, fixture), null, null, typeof(TSource).Assembly);

    private async Task<List<JobPosting>> MapOnlyAsync(string fixture)
    {
        using var host = Host(fixture);
        var source = (JobSourceBase)(object)host.Source<TSource>();
        var postings = new List<JobPosting>();
        await foreach (JobPosting posting in source.FetchUnvalidatedAsync(Query, TestContext.Current.CancellationToken))
        {
            postings.Add(posting);
        }

        return postings;
    }

    private async Task<List<JobPosting>> SearchAsync(string fixture)
    {
        using var host = Host(fixture);
        return await SourceTestHost.CollectAsync(host.Source<TSource>(), Query, TestContext.Current.CancellationToken);
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCase();

}
