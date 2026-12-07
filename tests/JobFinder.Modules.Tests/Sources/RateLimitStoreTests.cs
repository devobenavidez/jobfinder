using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Sources;
using JobFinder.Sources.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Modules.Tests.Sources;

/// <summary>SRC-013 (ADR-009): la API guarda el estado del limitador en Postgres.</summary>
public sealed class RateLimitStoreTests(ProfilesApiFixture api) : IClassFixture<ProfilesApiFixture>
{
    [Fact]
    public async Task SRC_013_api_keeps_rate_limit_state_in_the_database()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var start = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero);
        ISourceRateLimitStore store = api.Services.GetRequiredService<ISourceRateLimitStore>();

        await store.SaveAsync(new SourceRateLimitState("remotive", start, 3, null), ct);
        await store.SaveAsync(new SourceRateLimitState("remotive", start, 4, start.AddHours(2)), ct);
        await store.SaveAsync(new SourceRateLimitState("jobicy", start, 1, null), ct);

        // Otra instancia, como después de un reinicio: lee lo que quedó en la base.
        using IServiceScope scope = api.Services.CreateScope();
        IReadOnlyList<SourceRateLimitState> loaded = await ActivatorUtilities
            .CreateInstance(scope.ServiceProvider, store.GetType())
            .As<ISourceRateLimitStore>()
            .LoadAllAsync(ct);

        loaded.Should().BeEquivalentTo([
            new SourceRateLimitState("remotive", start, 4, start.AddHours(2)),
            new SourceRateLimitState("jobicy", start, 1, null),
        ]);
    }

    [Fact]
    public void SRC_013_database_store_wins_regardless_of_registration_order()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        ServiceCollection sourcesFirst = new();
        sourcesFirst.AddJobSources(configuration);
        sourcesFirst.AddJobFinderPersistence("Host=127.0.0.1;Database=none");

        sourcesFirst.Where(d => d.ServiceType == typeof(ISourceRateLimitStore))
            .Should().ContainSingle("si queda el de memoria, un reinicio olvida el cupo")
            .Which.ImplementationType!.Name.Should().Be("DatabaseSourceRateLimitStore");
    }
}

internal static class ObjectExtensions
{
    public static T As<T>(this object value) => (T)value;
}
