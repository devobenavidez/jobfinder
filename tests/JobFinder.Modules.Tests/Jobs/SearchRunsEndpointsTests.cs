using System.Net;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

public sealed class SearchRunsEndpointsTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public SearchRunsEndpointsTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private DateTimeOffset NowUtc => _api.Clock.GetUtcNow();

    private async Task<ProfileDetail> CreateProfileAsync(Func<ProfileDefinition, ProfileDefinition>? change = null)
    {
        ProfileDefinition definition = Profile() with { Name = $"Perfil {Guid.NewGuid():N}", Keywords = [".NET", $"k{Guid.NewGuid():N}"] };
        return await _api.Client.CreateOkAsync(change is null ? definition : change(definition));
    }

    private static JobPosting Offer(string source, string id, string title = "Senior .NET Developer", string company = "Acme") =>
        Posting(title: title, company: company, source: source, id: id, applyUrl: $"https://{source}.test/jobs/{id}") with
        {
            AllowedRegions = [Regions.Latam],
        };

    [Fact]
    public async Task JOB_001_run_uses_current_version_and_records_source_status()
    {
        ProfileDetail profile = await CreateProfileAsync();
        await _api.Client.UpdateOkAsync(profile.Id, profile.Definition with { ExcludedTerms = ["PHP"] });
        _api.Himalayas.Returns(Offer("himalayas", "h1"));
        _api.Jobicy.Fails();

        RunDetail run = await _api.Client.RunOkAsync(profile.Id);

        run.Run.ProfileVersion.Should().Be(2);
        run.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "himalayas", State = SourceRunState.Queried, Postings = 1 });
        run.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "jobicy", State = SourceRunState.Failed, Postings = 0 });
        run.Results.Should().ContainSingle().Which.Postings.Should().ContainSingle().Which.SourceId.Should().Be("himalayas");
        _api.Himalayas.Queries.Should().ContainSingle().Which.CountryCode.Should().Be("CO");
    }

    [Fact]
    public async Task JOB_001_archived_profile_cannot_run()
    {
        ProfileDetail profile = await CreateProfileAsync();
        (await _api.Client.PostAsync($"/api/profiles/{profile.Id}/archive")).EnsureSuccessStatusCode();

        using HttpResponseMessage response = await _api.Client.RunAsync(profile.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:profile-archived");
        _api.Sources.Should().OnlyContain(s => s.Calls == 0);
    }

    [Fact]
    public async Task JOB_001_runs_only_profile_sources_or_all()
    {
        ProfileDetail chosen = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        await _api.Client.RunOkAsync(chosen.Id);
        _api.Sources.Select(s => (s.Descriptor.Id, s.Calls)).Should().BeEquivalentTo([("himalayas", 1), ("getonbrd", 0), ("jobicy", 0), ("remotive", 0)]);

        ProfileDetail all = await CreateProfileAsync();
        RunDetail run = await _api.Client.RunOkAsync(all.Id);
        run.Run.Sources.Select(s => s.SourceId).Should().BeEquivalentTo(["himalayas", "getonbrd", "jobicy", "remotive"]);
    }

    [Fact]
    public async Task JOB_001_lists_previous_runs_and_opens_one()
    {
        ProfileDetail profile = await CreateProfileAsync();
        _api.Himalayas.Returns(Offer("himalayas", "p1"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);
        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Himalayas.Returns(Offer("himalayas", "p1"), Offer("himalayas", "p2", title: "Senior .NET Architect"));
        RunDetail second = await _api.Client.RunOkAsync(profile.Id);

        List<RunSummary> runs = await _api.Client.GetOkAsync<List<RunSummary>>($"/api/profiles/{profile.Id}/runs");
        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{first.Run.Id}");

        runs.Select(r => (r.Id, r.Total, r.New)).Should().Equal((second.Run.Id, 2, 1), (first.Run.Id, 1, 1));
        reopened.Results.Should().ContainSingle("la ejecución anterior se ve como quedó");
    }

    [Fact]
    public async Task JOB_001_unknown_profile_or_run_is_not_found()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Guid unknown = Guid.CreateVersion7();

        using HttpResponseMessage run = await _api.Client.RunAsync(unknown);
        using HttpResponseMessage list = await _api.Client.GetAsync(new Uri($"/api/profiles/{unknown}/runs", UriKind.Relative), ct);
        using HttpResponseMessage detail = await _api.Client.GetAsync(new Uri($"/api/runs/{unknown}", UriKind.Relative), ct);

        run.StatusCode.Should().Be(HttpStatusCode.NotFound);
        list.StatusCode.Should().Be(HttpStatusCode.NotFound);
        detail.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await detail.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:run-not-found");
        _api.Sources.Should().OnlyContain(s => s.Calls == 0);
    }

    [Fact]
    public async Task JOB_001_concurrent_runs_both_finish_and_share_the_call()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        _api.Himalayas.Returns(Offer("himalayas", "cc1"));
        _api.Himalayas.Delay = TimeSpan.FromMilliseconds(300);

        HttpResponseMessage[] responses = await Task.WhenAll(_api.Client.RunAsync(profile.Id), _api.Client.RunAsync(profile.Id));

        responses.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.Created, "dos búsquedas a la vez no se pisan");
        _api.Himalayas.Calls.Should().Be(1, "la segunda espera y reusa la respuesta fresca de la primera");
        foreach (HttpResponseMessage response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task JOB_001_previous_run_shows_postings_as_they_were()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        _api.Himalayas.Returns(Offer("himalayas", "asw1"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);

        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Himalayas.Returns(Offer("himalayas", "asw1", title: "Senior .NET Developer (reabierta)", company: "Acme Corp"));
        await _api.Client.RunOkAsync(profile.Id);

        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{first.Run.Id}");
        reopened.Results.Should().ContainSingle().Which.Postings.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Title = "Senior .NET Developer", Company = "Acme" }, "se ve como quedó, junto a su puntaje de entonces");
    }

    [Fact]
    public async Task JOB_001_run_summary_counts_what_the_detail_shows()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd", "himalayas"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "sum1", title: "Senior .NET Architect", company: "Globex"));
        _api.Himalayas.Returns(Offer("himalayas", "sum2"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);
        first.Results.Should().HaveCount(2);

        _api.Clock.Advance(TimeSpan.FromHours(25));
        _api.GetOnBoard.Returns();
        await _api.Client.RunOkAsync(profile.Id); // retira lo de Get on Board

        RunSummary listed = (await _api.Client.GetOkAsync<List<RunSummary>>($"/api/profiles/{profile.Id}/runs")).Single(r => r.Id == first.Run.Id);
        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{first.Run.Id}");
        reopened.Results.Should().ContainSingle();
        (listed.Total, listed.New).Should().Be((1, 1), "la lista cuenta lo mismo que se ve al abrirla");
        (reopened.Run.Total, reopened.Run.New).Should().Be((1, 1));
    }

    [Fact]
    public async Task JOB_008_group_keeps_each_source_posting_and_link()
    {
        ProfileDetail profile = await CreateProfileAsync();
        _api.Himalayas.Returns(Offer("himalayas", "g1", company: "Acme Inc."));
        _api.Jobicy.Returns(Offer("jobicy", "g1", title: "senior .net developer", company: "ACME") with { Mode = WorkMode.Remote });

        RunDetail run = await _api.Client.RunOkAsync(profile.Id);

        RunResultItem result = run.Results.Should().ContainSingle().Subject;
        result.Postings.Select(p => (p.SourceId, p.SourceName, p.Title, p.Company, p.ApplyUrl.ToString())).Should().BeEquivalentTo([
            ("himalayas", "Fuente himalayas", "Senior .NET Developer", "Acme Inc.", "https://himalayas.test/jobs/g1"),
            ("jobicy", "Fuente jobicy", "senior .net developer", "ACME", "https://jobicy.test/jobs/g1"),
        ]);
        result.Postings[0].SourceId.Should().Be("jobicy", "la de mejor puntaje encabeza el grupo (modalidad confirmada)");
    }

    [Fact]
    public async Task JOB_009_new_only_when_group_unseen_for_profile()
    {
        ProfileDetail profile = await CreateProfileAsync();
        ProfileDetail other = await CreateProfileAsync();
        _api.Himalayas.Returns(Offer("himalayas", "n1"));
        (await _api.Client.RunOkAsync(profile.Id)).Results.Should().OnlyContain(r => r.IsNew, "la primera ejecución es toda nueva");

        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Himalayas.Returns(Offer("himalayas", "n1"), Offer("himalayas", "n2", title: "Senior .NET Lead"));
        _api.Jobicy.Returns(Offer("jobicy", "n1-copy", company: "Acme"));
        RunDetail second = await _api.Client.RunOkAsync(profile.Id);

        second.Results.Select(r => (r.Postings[0].ExternalId, r.IsNew)).Should().BeEquivalentTo([("n1", false), ("n2", true)],
            "lo ya visto no es nuevo, aunque llegue por otra fuente");
        (await _api.Client.RunOkAsync(other.Id)).Results.Should().OnlyContain(r => r.IsNew, "es por perfil");
    }

    [Fact]
    public async Task JOB_009_reappearing_posting_is_not_new()
    {
        ProfileDetail profile = await CreateProfileAsync();
        _api.Himalayas.Returns(Offer("himalayas", "r1"));
        await _api.Client.RunOkAsync(profile.Id);

        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Himalayas.Returns();
        (await _api.Client.RunOkAsync(profile.Id)).Results.Should().BeEmpty();

        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Himalayas.Returns(Offer("himalayas", "r1"));
        (await _api.Client.RunOkAsync(profile.Id)).Results.Should().ContainSingle().Which.IsNew.Should().BeFalse();
    }

    [Fact]
    public async Task JOB_009_retired_getonbrd_posting_that_returns_is_not_new()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "back1"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);
        DateTimeOffset firstSeen = first.Results.Should().ContainSingle().Subject.FirstSeenAt;

        _api.Clock.Advance(TimeSpan.FromHours(25));
        _api.GetOnBoard.Returns();
        (await _api.Client.RunOkAsync(profile.Id)).Results.Should().BeEmpty("se retiró por los términos de Get on Board");

        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.GetOnBoard.Returns(Offer("getonbrd", "back1"));
        RunResultItem back = (await _api.Client.RunOkAsync(profile.Id)).Results.Should().ContainSingle().Subject;

        back.IsNew.Should().BeFalse("lo que desaparece y vuelve no es nuevo, aunque se haya retirado");
        back.FirstSeenAt.Should().Be(firstSeen);
    }

    [Fact]
    public async Task JOB_010_fresh_cache_skips_the_call()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas", "remotive"] });
        _api.Himalayas.Returns(Offer("himalayas", "c1"));
        _api.Remotive.Returns(Offer("remotive", "c2", title: "Senior .NET Engineer", company: "Globex"));
        await _api.Client.RunOkAsync(profile.Id);

        _api.Clock.Advance(TimeSpan.FromHours(2)); // Himalayas reusa 1 h; Remotive 6 h
        RunDetail run = await _api.Client.RunOkAsync(profile.Id);

        _api.Himalayas.Calls.Should().Be(2);
        _api.Remotive.Calls.Should().Be(1, "su respuesta tiene 2 h y se reusa hasta 6 h");
        run.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "remotive", State = SourceRunState.Cached, Postings = 1 });
        run.Results.Should().HaveCount(2);
    }

    [Fact]
    public async Task JOB_010_limited_or_failed_source_uses_saved_response_with_age()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas", "jobicy"] });
        _api.Himalayas.Returns(Offer("himalayas", "s1"));
        _api.Jobicy.Returns(Offer("jobicy", "s2", title: "Senior .NET Architect", company: "Initech"));
        DateTimeOffset fetched = NowUtc;
        await _api.Client.RunOkAsync(profile.Id);

        _api.Clock.Advance(TimeSpan.FromDays(2));
        _api.Himalayas.Limited(TimeSpan.FromMinutes(30));
        _api.Jobicy.Fails();
        RunDetail run = await _api.Client.RunOkAsync(profile.Id);

        run.Run.Sources.Should().ContainEquivalentOf(new
        {
            SourceId = "himalayas", State = SourceRunState.Limited, Postings = 1,
            DataFetchedAt = fetched, LimitedUntil = NowUtc.AddMinutes(30),
        });
        run.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "jobicy", State = SourceRunState.Failed, Postings = 1, DataFetchedAt = fetched });
        run.Results.Should().HaveCount(2, "la búsqueda sigue con lo guardado");
    }

    [Fact]
    public async Task JOB_010_without_saved_response_source_has_no_data()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas", "jobicy"] });
        _api.Himalayas.Limited(TimeSpan.FromHours(1));
        _api.Jobicy.Returns(Offer("jobicy", "w1"));

        RunDetail run = await _api.Client.RunOkAsync(profile.Id);

        run.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "himalayas", State = SourceRunState.Limited, Postings = 0, DataFetchedAt = (DateTimeOffset?)null });
        run.Results.Should().ContainSingle();
    }

    [Fact]
    public async Task JOB_011_getonbrd_response_older_than_24h_is_not_used()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "gob1"));
        await _api.Client.RunOkAsync(profile.Id);

        _api.Clock.Advance(TimeSpan.FromHours(23));
        _api.GetOnBoard.Fails();
        (await _api.Client.RunOkAsync(profile.Id)).Results.Should().ContainSingle("con 23 h todavía se puede usar de respaldo");

        _api.Clock.Advance(TimeSpan.FromHours(2));
        RunDetail late = await _api.Client.RunOkAsync(profile.Id);
        late.Results.Should().BeEmpty("con 25 h los términos de Get on Board no permiten usarla");
        late.Run.Sources.Should().ContainEquivalentOf(new { SourceId = "getonbrd", State = SourceRunState.Failed, Postings = 0 });
    }

    [Fact]
    public async Task JOB_011_unconfirmed_getonbrd_postings_are_removed_after_24h()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd", "himalayas"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "x1", company: "Acme"));
        _api.Himalayas.Returns(Offer("himalayas", "x1", company: "Acme"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);
        first.Results.Should().ContainSingle().Which.Postings.Should().HaveCount(2);

        _api.Clock.Advance(TimeSpan.FromHours(25));
        _api.GetOnBoard.Returns();
        _api.Himalayas.Returns(Offer("himalayas", "x1", company: "Acme"));
        await _api.Client.RunOkAsync(profile.Id);

        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{first.Run.Id}");
        reopened.Results.Should().ContainSingle().Which.Postings.Should().ContainSingle()
            .Which.SourceId.Should().Be("himalayas", "el enlace de Get on Board sale del grupo; el de Himalayas queda");
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        (await db.JobPostings.AnyAsync(p => p.SourceId == "getonbrd" && p.ExternalId == "x1", TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task JOB_011_detail_hides_getonbrd_postings_unconfirmed_for_24h()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd", "himalayas"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "hide1", title: "Senior .NET Architect", company: "Globex"));
        _api.Himalayas.Returns(Offer("himalayas", "hide2"));
        RunDetail run = await _api.Client.RunOkAsync(profile.Id);
        run.Results.Should().HaveCount(2);

        _api.Clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(30)); // antes de la pasada de cada hora

        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{run.Run.Id}");
        reopened.Results.Should().ContainSingle("Get on Board nunca se muestra con 24 h o más")
            .Which.Postings.Should().ContainSingle().Which.SourceId.Should().Be("himalayas");
        RunSummary listed = (await _api.Client.GetOkAsync<List<RunSummary>>($"/api/profiles/{profile.Id}/runs")).Single(r => r.Id == run.Run.Id);
        listed.Total.Should().Be(1, "la lista tampoco cuenta lo vencido");
    }

    [Fact]
    public async Task JOB_011_identities_keep_no_posting_content()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"] });
        const string slug = "senior-net-developer-acme-remote-ab12";
        _api.GetOnBoard.Returns(Offer("getonbrd", slug));
        await _api.Client.RunOkAsync(profile.Id);

        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        List<PostingIdentity> identities = await db.PostingIdentities.AsNoTracking().ToListAsync(ct);
        identities.Should().Contain(i => i.Key == PostingIdentity.KeyOf("getonbrd", slug));
        identities.Should().NotContain(i => i.Key.Contains("acme", StringComparison.OrdinalIgnoreCase),
            "el id de Get on Board lleva título y empresa: no puede quedar más de 24 h");

        // La migración calcula la misma clave para lo que ya estaba guardado.
        string fromSql = await db.Database
            .SqlQueryRaw<string>($"SELECT {PostingIdentity.KeySql} AS \"Value\" FROM (VALUES ('getonbrd', '{slug}')) AS t(source_id, external_id)")
            .SingleAsync(ct);
        fromSql.Should().Be(PostingIdentity.KeyOf("getonbrd", slug));
    }

    [Fact]
    public async Task JOB_011_unknown_source_is_treated_as_the_strictest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Guid id = Guid.CreateVersion7();
        using (IServiceScope scope = _api.Services.CreateScope())
        {
            JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
            db.JobPostings.Add(new StoredPosting
            {
                Id = id, SourceId = "fuente-quitada", ExternalId = "old-1", GroupId = Guid.CreateVersion7(),
                NormalizedApplyUrl = "https://quitada.test/jobs/old-1", CompanyTitleKey = "acme|x", Data = "{}",
                FirstSeenAt = NowUtc.AddDays(-3), LastConfirmedAt = NowUtc.AddDays(-2),
            });
            await db.SaveChangesAsync(ct);
        }

        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        await _api.Client.RunOkAsync(profile.Id); // el retiro corre al buscar

        using IServiceScope check = _api.Services.CreateScope();
        (await check.ServiceProvider.GetRequiredService<JobFinderDbContext>().JobPostings.AnyAsync(p => p.Id == id, ct))
            .Should().BeFalse("sin saber los términos de una fuente que ya no está, se aplica el plazo más estricto");
    }

    [Fact]
    public async Task JOB_011_hourly_removal_waits_for_a_running_search()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        _api.Himalayas.Returns(Offer("himalayas", "wait1"));
        _api.Himalayas.Hold = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Task<HttpResponseMessage> running = _api.Client.RunAsync(profile.Id);
        await _api.Himalayas.Entered.Task.WaitAsync(ct); // la búsqueda tiene el turno y está a medio camino
        using PostingRetirementService retirement = ActivatorUtilities.CreateInstance<PostingRetirementService>(_api.Services);
        Task removal = retirement.StartAsync(ct);
        await Task.Delay(300, ct);
        bool removalWaited = !removal.IsCompleted;

        _api.Himalayas.Hold.SetResult();
        using HttpResponseMessage response = await running;
        await removal;
        await retirement.StopAsync(ct);

        removalWaited.Should().BeTrue("el retiro no borra entre la carga y el guardado de una búsqueda");
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task JOB_011_unknown_source_is_hidden_when_read()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ProfileDetail profile = await CreateProfileAsync();
        JobPosting old = Offer("fuente-quitada", "u-old", title: "Senior .NET Architect", company: "Globex");
        JobPosting recent = Offer("fuente-quitada", "u-new", title: "Senior .NET Lead", company: "Initech");
        Guid runId = Guid.CreateVersion7(), oldId = Guid.CreateVersion7(), recentId = Guid.CreateVersion7();
        using (IServiceScope scope = _api.Services.CreateScope())
        {
            JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
            StoredPosting Stored(Guid id, JobPosting p, TimeSpan age) => new()
            {
                Id = id, SourceId = p.SourceId, ExternalId = p.ExternalId, GroupId = id,
                NormalizedApplyUrl = p.ApplyUrl.ToString(), CompanyTitleKey = p.Company + "|" + p.Title,
                Data = System.Text.Json.JsonSerializer.Serialize(p, ProfileJson.Options),
                FirstSeenAt = NowUtc - age, LastConfirmedAt = NowUtc - age,
            };
            db.JobPostings.AddRange(Stored(oldId, old, TimeSpan.FromHours(25)), Stored(recentId, recent, TimeSpan.FromHours(1)));
            var run = new SearchRun { Id = runId, ProfileId = profile.Id, ProfileVersion = 1, StartedAt = NowUtc, FinishedAt = NowUtc, Sources = "[]" };
            run.Results.Add(new SearchRunResult { GroupId = oldId, PostingIds = [oldId], Score = 50, Factors = "[]", EligibilityConfirmed = true });
            run.Results.Add(new SearchRunResult { GroupId = recentId, PostingIds = [recentId], Score = 40, Factors = "[]", EligibilityConfirmed = true });
            db.SearchRuns.Add(run);
            await db.SaveChangesAsync(ct);
        }

        RunDetail detail = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{runId}");

        detail.Results.Should().ContainSingle("sin saber los términos de una fuente que ya no está, se aplican 24 h")
            .Which.Postings.Should().ContainSingle().Which.ExternalId.Should().Be("u-new");
    }

    [Fact]
    public async Task JOB_011_detail_hides_explanation_of_expired_getonbrd_before_removal()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd", "himalayas"] });
        _api.GetOnBoard.Returns(Offer("getonbrd", "exp1", company: "Acme") with { Mode = WorkMode.Remote });
        _api.Himalayas.Returns(Offer("himalayas", "exp1", company: "Acme"));
        RunDetail run = await _api.Client.RunOkAsync(profile.Id);
        RunResultItem mixed = run.Results.Should().ContainSingle().Subject;
        mixed.Postings[0].SourceId.Should().Be("getonbrd", "su modalidad confirmada le da el mejor puntaje");

        _api.Clock.Advance(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(30)); // antes de la pasada de cada hora

        RunResultItem reopened = (await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{run.Run.Id}")).Results.Should().ContainSingle().Subject;
        (reopened.Score, reopened.Factors.Count, reopened.Postings.Single().SourceId).Should().Be(
            (mixed.Score, 0, "himalayas"), "la explicación salió de la oferta de Get on Board, ya vencida");
    }

    [Fact]
    public async Task JOB_011_removal_clears_explanations_taken_from_getonbrd()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd", "himalayas"] });
        _api.GetOnBoard.Returns(
            Offer("getonbrd", "only1", title: "Senior .NET Architect", company: "Globex"),
            Offer("getonbrd", "mix1", company: "Acme") with { Mode = WorkMode.Remote });
        _api.Himalayas.Returns(
            Offer("himalayas", "mix1", company: "Acme"),
            Offer("himalayas", "own1", title: "Senior .NET Lead", company: "Initech"));
        RunDetail first = await _api.Client.RunOkAsync(profile.Id);
        first.Results.Should().HaveCount(3).And.OnlyContain(r => r.Factors.Count > 0);
        Guid mixed = first.Results.Single(r => r.Postings.Count == 2).GroupId;
        first.Results.Single(r => r.GroupId == mixed).Postings[0].SourceId.Should().Be("getonbrd", "su modalidad confirmada le da el mejor puntaje");

        _api.Clock.Advance(TimeSpan.FromHours(25));
        _api.GetOnBoard.Returns();
        await _api.Client.RunOkAsync(profile.Id); // retira lo de Get on Board

        using IServiceScope scope = _api.Services.CreateScope();
        Dictionary<Guid, string> factors = await scope.ServiceProvider.GetRequiredService<JobFinderDbContext>().SearchRunResults.AsNoTracking()
            .Where(r => r.RunId == first.Run.Id)
            .ToDictionaryAsync(r => r.GroupId, r => r.Factors, ct);
        Guid onlyGob = first.Results.Single(r => r.Postings is [{ ExternalId: "only1" }]).GroupId;
        Guid own = first.Results.Single(r => r.Postings is [{ ExternalId: "own1" }]).GroupId;
        factors[onlyGob].Should().Be("[]", "la explicación salió de la oferta de Get on Board");
        factors[mixed].Should().Be("[]", "la mejor oferta del grupo era la de Get on Board");
        factors[own].Should().NotBe("[]", "lo de otras fuentes no se toca");

        RunDetail reopened = await _api.Client.GetOkAsync<RunDetail>($"/api/runs/{first.Run.Id}");
        RunResultItem mixedNow = reopened.Results.Single(r => r.GroupId == mixed);
        (mixedNow.Score, mixedNow.Factors.Count, mixedNow.Postings.Single().SourceId).Should().Be(
            (first.Results.Single(r => r.GroupId == mixed).Score, 0, "himalayas"), "el puntaje queda; la explicación y el enlace de Get on Board no");
    }

    [Fact]
    public async Task JOB_011_removal_runs_at_startup()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using (IServiceScope scope = _api.Services.CreateScope())
        {
            JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
            db.JobPostings.Add(new StoredPosting
            {
                Id = Guid.CreateVersion7(), SourceId = "getonbrd", ExternalId = "startup-old", GroupId = Guid.CreateVersion7(),
                NormalizedApplyUrl = "https://getonbrd.test/jobs/startup-old", CompanyTitleKey = "acme|x", Data = "{}",
                FirstSeenAt = NowUtc.AddDays(-3), LastConfirmedAt = NowUtc.AddDays(-2),
            });
            await db.SaveChangesAsync(ct);
        }

        using PostingRetirementService retirement = ActivatorUtilities.CreateInstance<PostingRetirementService>(_api.Services);
        await retirement.StartAsync(ct);
        await retirement.StopAsync(ct);

        using IServiceScope check = _api.Services.CreateScope();
        (await check.ServiceProvider.GetRequiredService<JobFinderDbContext>().JobPostings
            .AnyAsync(p => p.ExternalId == "startup-old", ct)).Should().BeFalse();
    }
}
