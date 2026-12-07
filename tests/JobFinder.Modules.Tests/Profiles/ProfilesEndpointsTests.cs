using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Sources;
using JobFinder.Persistence;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobFinder.Modules.Tests.Profiles;

/// <summary>Endpoints de perfiles contra Postgres real (PRF-003, PRF-004, PRF-005, PRF-007, PRF-008).</summary>
[Trait("Category", "Integration")]
public sealed class ProfilesEndpointsTests(ProfilesApiFixture api) : IClassFixture<ProfilesApiFixture>
{
    private HttpClient Client => api.Client;

    [Fact]
    public async Task PRF_003_update_with_changes_creates_new_version()
    {
        ProfileDetail created = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("dotnet")));

        UpdateProfileResponse updated = await Client.UpdateOkAsync(created.Id, created.Definition with { Keywords = [".net", "azure"] });

        created.CurrentVersion.Should().Be(1);
        updated.VersionCreated.Should().BeTrue();
        updated.Profile.CurrentVersion.Should().Be(2);
        updated.Profile.Definition.Keywords.Should().Equal(".net", "azure");
    }

    [Fact]
    public async Task PRF_003_update_without_changes_keeps_version()
    {
        ProfileDetail created = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("same")));

        // Equivalente tras normalizar: espacios y orden de valores cerrados no son cambios.
        UpdateProfileResponse updated = await Client.UpdateOkAsync(created.Id, created.Definition with
        {
            Name = $"  {created.Definition.Name} ",
            ResidenceCountry = "co",
        });

        updated.VersionCreated.Should().BeFalse();
        updated.Profile.CurrentVersion.Should().Be(1);
    }

    [Fact]
    public async Task PRF_003_previous_versions_are_unchanged()
    {
        ProfileDetail created = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("immutable")));
        string before = await StoredDefinitionAsync(created.Id, 1);

        await Client.UpdateOkAsync(created.Id, created.Definition with { StaleAfterDays = 30 });
        await Client.UpdateOkAsync(created.Id, created.Definition with { StaleAfterDays = 45 });

        (await StoredDefinitionAsync(created.Id, 1)).Should().Be(before);
        List<ProfileVersionItem> versions = await Client.GetOkAsync<List<ProfileVersionItem>>($"/api/profiles/{created.Id}/versions");
        versions.Select(v => v.Definition.StaleAfterDays).Should().Equal(21, 30, 45);
    }

    [Fact]
    public async Task PRF_004_active_profile_names_are_unique_ignoring_case_and_spaces()
    {
        string name = Unique("Angular");
        await Client.CreateOkAsync(ProfileTestData.Valid(name));

        using HttpResponseMessage duplicate = await Client.CreateAsync(ProfileTestData.Valid($"  {name.ToUpperInvariant()} "));

        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await duplicate.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:profile-name-taken");

        ProfileDetail other = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("other")));
        using HttpResponseMessage rename = await Client.UpdateAsync(other.Id, other.Definition with { Name = name });
        rename.StatusCode.Should().Be(HttpStatusCode.Conflict, "renombrar tampoco puede chocar con un activo");
    }

    [Fact]
    public async Task PRF_004_archived_profile_may_share_name()
    {
        string name = Unique("Architect");
        ProfileDetail first = await Client.CreateOkAsync(ProfileTestData.Valid(name));
        (await Client.PostAsync($"/api/profiles/{first.Id}/archive")).EnsureSuccessStatusCode();

        ProfileDetail second = await Client.CreateOkAsync(ProfileTestData.Valid(name));

        second.Definition.Name.Should().Be(name);
    }

    [Fact]
    public async Task PRF_005_archive_keeps_versions_and_hides_from_active()
    {
        ProfileDetail created = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("archive")));
        await Client.UpdateOkAsync(created.Id, created.Definition with { Keywords = ["go"] });

        using HttpResponseMessage archived = await Client.PostAsync($"/api/profiles/{created.Id}/archive");

        archived.StatusCode.Should().Be(HttpStatusCode.OK);
        List<ProfileSummary> active = await Client.GetOkAsync<List<ProfileSummary>>("/api/profiles");
        List<ProfileSummary> all = await Client.GetOkAsync<List<ProfileSummary>>("/api/profiles?includeArchived=true");
        active.Should().NotContain(p => p.Id == created.Id);
        all.Should().ContainSingle(p => p.Id == created.Id).Which.Archived.Should().BeTrue();
        (await Client.GetOkAsync<List<ProfileVersionItem>>($"/api/profiles/{created.Id}/versions")).Should().HaveCount(2);

        (await Client.PostAsync($"/api/profiles/{created.Id}/unarchive")).EnsureSuccessStatusCode();
        (await Client.GetOkAsync<List<ProfileSummary>>("/api/profiles")).Should().Contain(p => p.Id == created.Id);
    }

    [Fact]
    public async Task PRF_005_unarchive_fails_when_name_taken()
    {
        string name = Unique("taken");
        ProfileDetail first = await Client.CreateOkAsync(ProfileTestData.Valid(name));
        (await Client.PostAsync($"/api/profiles/{first.Id}/archive")).EnsureSuccessStatusCode();
        await Client.CreateOkAsync(ProfileTestData.Valid(name));

        using HttpResponseMessage unarchive = await Client.PostAsync($"/api/profiles/{first.Id}/unarchive");

        unarchive.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.GetOkAsync<ProfileDetail>($"/api/profiles/{first.Id}")).ArchivedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task PRF_007_versions_list_dates_and_changed_fields()
    {
        ProfileDetail created = await Client.CreateOkAsync(ProfileTestData.Valid(Unique("history")));
        api.Clock.Advance(TimeSpan.FromDays(2));
        await Client.UpdateOkAsync(created.Id, created.Definition with { Keywords = ["rust"], StaleAfterDays = 30 });

        List<ProfileVersionItem> versions = await Client.GetOkAsync<List<ProfileVersionItem>>($"/api/profiles/{created.Id}/versions");

        versions.Select(v => v.Number).Should().Equal(1, 2);
        versions[0].ChangedFields.Should().BeEmpty();
        versions[1].ChangedFields.Should().BeEquivalentTo("keywords", "staleAfterDays");
        (versions[1].CreatedAt - versions[0].CreatedAt).Should().Be(TimeSpan.FromDays(2));
    }

    [Fact]
    public async Task PRF_008_api_rejects_invalid_definition_with_problem_details()
    {
        using HttpResponseMessage response = await Client.CreateAsync(new ProfileDefinition { Name = Unique("bad"), Keywords = ["x"], ResidenceCountry = "Colombia" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        JsonElement problem = await response.ProblemAsync();
        problem.GetProperty("type").GetString().Should().Be("urn:selrole:problem:profile-invalid");
        problem.GetProperty("errors").GetProperty("residenceCountry")[0].GetString().Should().Contain("ISO 3166-1");
    }

    [Fact]
    public async Task PRF_008_schema_endpoint_serves_current_schema()
    {
        JsonObject served = await Client.GetOkAsync<JsonObject>("/api/profiles/schema");

        JsonNode.DeepEquals(served, ProfileSchema.Generate()).Should().BeTrue();
    }

    [Fact]
    public async Task PRF_002_catalog_serves_the_closed_vocabularies()
    {
        ProfileCatalog catalog = await Client.GetOkAsync<ProfileCatalog>("/api/profiles/catalog");

        catalog.Countries.Should().BeEquivalentTo(CountryCodes.All).And.BeInAscendingOrder(StringComparer.Ordinal);
        catalog.Regions.Should().BeEquivalentTo(Regions.All);
    }

    [Fact]
    public async Task Profile_not_found_is_problem_details()
    {
        using HttpResponseMessage response = await Client.GetAsync(new Uri($"/api/profiles/{Guid.CreateVersion7()}", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:profile-not-found");
    }

    [Fact]
    public async Task Sources_endpoint_lists_registered_descriptors()
    {
        List<SourceInfo> sources = await Client.GetOkAsync<List<SourceInfo>>("/api/sources");

        sources.Select(s => s.Id).Should().BeEquivalentTo("himalayas", "getonbrd", "jobicy", "remotive");
        sources.Should().AllSatisfy(s => s.AttributionText.Should().NotBeNullOrWhiteSpace());
        sources.Single(s => s.Id == "remotive").Capabilities.Should().BeEmpty();
        sources.Single(s => s.Id == "himalayas").Capabilities.Should().Contain("Keyword");
    }

    private async Task<string> StoredDefinitionAsync(Guid profileId, int number)
    {
        using IServiceScope scope = api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        return await db.SearchProfileVersions.AsNoTracking()
            .Where(v => v.ProfileId == profileId && v.Number == number)
            .Select(v => v.Definition)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private static string Unique(string name) => $"{name} {Guid.NewGuid():N}"[..Math.Min(60, name.Length + 33)];
}
