using System.Net;
using System.Net.Http.Json;
using JobFinder.Modules.Applications;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Applications;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Persistence.Jobs;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JobFinder.Modules.Tests.Jobs.JobTestData;

namespace JobFinder.Modules.Tests.Jobs;

/// <summary>JF-010: ocultar, bloquear empresas y ofertas cerradas (JOB-012…JOB-016, ADR-011).</summary>
public sealed class HideBlockCloseTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public HideBlockCloseTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset NowUtc => _api.Clock.GetUtcNow();

    private async Task<ProfileDetail> CreateProfileAsync(params string[] sources)
    {
        ProfileDefinition definition = Profile() with { Name = $"Perfil {Guid.NewGuid():N}", Keywords = [".NET"], Sources = sources };
        return await Client.CreateOkAsync(definition);
    }

    /// <summary>Oferta con empresa y URL únicas: no se agrupa con las de otros tests.</summary>
    private static JobPosting Offer(string source, string company, string? id = null) =>
        Posting(title: "Senior .NET Developer", company: company, source: source, id: id ?? Guid.NewGuid().ToString("N")) with
        {
            ApplyUrl = new Uri($"https://{source}.test/jobs/{Guid.NewGuid():N}"),
            AllowedRegions = [Regions.Latam],
        };

    private static string Company() => $"Initech {Guid.NewGuid():N}";

    private static IEnumerable<string> Companies(RunDetail run) => run.Results.Select(r => r.Postings[0].Company);

    // ---------- JOB-012: empresas bloqueadas ----------

    [Fact]
    public async Task JOB_012_blocked_company_is_left_out_of_every_profile()
    {
        ProfileDetail first = await CreateProfileAsync("himalayas");
        ProfileDetail second = await CreateProfileAsync("himalayas");
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", company), Offer("himalayas", "Otra " + company));
        (await Client.RunOkAsync(first.Id)).Results.Should().HaveCount(2);

        BlockedCompanyItem blocked = await BlockAsync(company);
        _api.Clock.Advance(TimeSpan.FromHours(2));

        blocked.CompanyName.Should().Be(company);
        Companies(await Client.RunOkAsync(first.Id)).Should().Equal("Otra " + company);
        Companies(await Client.RunOkAsync(second.Id)).Should().Equal("Otra " + company);
    }

    [Fact]
    public async Task JOB_012_company_match_is_normalized()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        string name = $"Initech{Guid.NewGuid():N}";
        _api.Himalayas.Returns(Offer("himalayas", $"{name} Inc."));

        await BlockAsync($"  {name.ToUpperInvariant()}, S.A.S. ");

        (await Client.RunOkAsync(profile.Id)).Results.Should().BeEmpty("mayúsculas, puntuación y sufijos no cuentan (JOB-007)");
    }

    [Fact]
    public async Task JOB_012_block_reports_applications_and_keeps_them()
    {
        string company = Company();
        ApplicationDetail application = await Client.ManualAsync(new ManualApplicationRequest(
            "Dev", company, DateOnly.FromDateTime(NowUtc.UtcDateTime), null, "LinkedIn", null, null, null)).OkAsync();

        BlockedCompanyItem blocked = await BlockAsync(company + " LLC");

        blocked.Applications.Should().Be(1, "se avisa cuántas postulaciones tiene la empresa");
        ApplicationDetail after = await Client.DetailAsync(application.Summary.Id);
        after.Summary.Should().BeEquivalentTo(application.Summary, "bloquear nunca toca postulaciones");
        (await Client.GetFromJsonAsync<List<BlockedCompanyItem>>("/api/blocked-companies", ProfileJson.Options, Ct))!
            .Should().ContainSingle(b => b.Id == blocked.Id).Which.Applications.Should().Be(1);
    }

    [Fact]
    public async Task JOB_012_unblock_shows_it_again()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", company));
        BlockedCompanyItem blocked = await BlockAsync(company);
        (await Client.RunOkAsync(profile.Id)).Results.Should().BeEmpty();

        (await Client.DeleteAsync($"/api/blocked-companies/{blocked.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _api.Clock.Advance(TimeSpan.FromHours(2));

        Companies(await Client.RunOkAsync(profile.Id)).Should().Equal(company);
        (await Client.DeleteAsync($"/api/blocked-companies/{blocked.Id}", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task JOB_012_blocking_twice_is_one_entry_and_name_is_required()
    {
        string company = Company();
        BlockedCompanyItem first = await BlockAsync(company);
        BlockedCompanyItem second = await BlockAsync(company.ToUpperInvariant());

        second.Id.Should().Be(first.Id);
        using HttpResponseMessage empty = await Client.PostAsJsonAsync("/api/blocked-companies", new BlockCompanyRequest("  "), ProfileJson.Options, Ct);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---------- JOB-013: ofertas ocultas ----------

    [Fact]
    public async Task JOB_013_hidden_group_is_left_out_of_later_runs()
    {
        ProfileDetail first = await CreateProfileAsync("himalayas");
        ProfileDetail second = await CreateProfileAsync("himalayas");
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", company), Offer("himalayas", "Otra " + company));
        RunDetail run = await Client.RunOkAsync(first.Id);
        Guid group = run.Results.Single(r => r.Postings[0].Company == company).GroupId;

        HiddenGroupItem hidden = await HideAsync(group, "No me interesa");
        _api.Clock.Advance(TimeSpan.FromHours(2));

        hidden.Reason.Should().Be("No me interesa");
        hidden.Title.Should().Be("Senior .NET Developer");
        Companies(await Client.RunOkAsync(first.Id)).Should().Equal("Otra " + company);
        Companies(await Client.RunOkAsync(second.Id)).Should().Equal("Otra " + company);
    }

    [Fact]
    public async Task JOB_013_group_with_application_cannot_be_hidden()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        _api.Himalayas.Returns(Offer("himalayas", Company()));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        RunResultItem item = run.Results.Single();
        await Client.MarkAsync(new MarkAppliedRequest(run.Run.Id, item.GroupId, "himalayas", item.Postings[0].ExternalId, null, null)).OkAsync();

        using HttpResponseMessage response = await Client.PostAsJsonAsync("/api/hidden-groups", new HideGroupRequest(item.GroupId, null), ProfileJson.Options, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:group-applied");
    }

    [Fact]
    public async Task JOB_013_unhide_shows_it_again()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", company));
        Guid group = (await Client.RunOkAsync(profile.Id)).Results.Single().GroupId;
        await HideAsync(group, null);

        (await Client.DeleteAsync($"/api/hidden-groups/{group}", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _api.Clock.Advance(TimeSpan.FromHours(2));

        Companies(await Client.RunOkAsync(profile.Id)).Should().Equal(company);
        (await Client.GetFromJsonAsync<List<HiddenGroupItem>>("/api/hidden-groups", ProfileJson.Options, Ct))!
            .Should().NotContain(h => h.GroupId == group);
    }

    [Fact]
    public async Task JOB_013_unknown_group_is_not_found()
    {
        using HttpResponseMessage response = await Client.PostAsJsonAsync("/api/hidden-groups", new HideGroupRequest(Guid.NewGuid(), null), ProfileJson.Options, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---------- JOB-014: marcas en ejecuciones anteriores ----------

    [Fact]
    public async Task JOB_014_previous_run_marks_hidden_blocked_and_closed()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        string hiddenCo = Company(), blockedCo = Company(), closedCo = Company(), keptCo = Company();
        _api.Himalayas.Returns(
            Offer("himalayas", hiddenCo), Offer("himalayas", blockedCo),
            Offer("himalayas", closedCo) with { ExpiresAt = NowUtc.AddHours(1) },
            Offer("himalayas", keptCo));
        RunDetail before = await Client.RunOkAsync(profile.Id);

        await HideAsync(before.Results.Single(r => r.Postings[0].Company == hiddenCo).GroupId, null);
        await BlockAsync(blockedCo);
        _api.Clock.Advance(TimeSpan.FromHours(2)); // el de closedCo vence

        RunDetail again = (await Client.GetFromJsonAsync<RunDetail>($"/api/runs/{before.Run.Id}", ProfileJson.Options, Ct))!;
        again.Results.Should().HaveCount(4, "una ejecución anterior se abre como quedó (JOB-001)");
        RunResultItem Mark(string company) => again.Results.Single(r => r.Postings[0].Company == company);
        Mark(hiddenCo).Hidden.Should().BeTrue();
        Mark(blockedCo).CompanyBlocked.Should().BeTrue();
        Mark(closedCo).Closed.Should().BeTrue();
        Mark(keptCo).Should().BeEquivalentTo(new { Hidden = false, CompanyBlocked = false, Closed = false });
        (await Client.GetFromJsonAsync<List<RunSummary>>($"/api/profiles/{profile.Id}/runs", ProfileJson.Options, Ct))!
            .Single(r => r.Id == before.Run.Id).Total.Should().Be(4, "la lista cuenta lo mismo que el detalle");
    }

    [Fact]
    public async Task JOB_014_hidden_and_closed_do_not_count_as_new()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        JobPosting hidden = Offer("himalayas", Company());
        JobPosting expired = Offer("himalayas", Company()) with { ExpiresAt = NowUtc.AddMinutes(-1) };
        JobPosting kept = Offer("himalayas", Company());
        _api.Himalayas.Returns(hidden, kept);
        Guid hiddenGroup = (await Client.RunOkAsync(profile.Id)).Results.Single(r => r.Postings[0].Company == hidden.Company).GroupId;
        await HideAsync(hiddenGroup, null);
        _api.Himalayas.Returns(hidden, expired, kept);
        _api.Clock.Advance(TimeSpan.FromHours(2));

        RunDetail run = await Client.RunOkAsync(profile.Id);

        run.Run.Total.Should().Be(1);
        run.Run.New.Should().Be(0);
        Companies(run).Should().Equal(kept.Company);
    }

    // ---------- JOB-016: ofertas cerradas ----------

    [Fact]
    public async Task JOB_016_expired_posting_is_left_out()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas");
        string open = Company(), expired = Company();
        _api.Himalayas.Returns(
            Offer("himalayas", open) with { ExpiresAt = NowUtc.AddDays(5) },
            Offer("himalayas", expired) with { ExpiresAt = NowUtc.AddSeconds(-1) });

        Companies(await Client.RunOkAsync(profile.Id)).Should().Equal(open);

        StoredPosting stored = await PostingAsync(expired);
        stored.ClosedBy.Should().Be(ClosureReason.Expired);
    }

    [Fact]
    public async Task JOB_016_source_closed_posting_is_left_out()
    {
        ProfileDetail profile = await CreateProfileAsync("jobicy");
        JobPosting closing = Offer("jobicy", Company()), open = Offer("jobicy", Company());
        _api.Jobicy.Returns(closing, open);
        await Client.RunOkAsync(profile.Id);
        _api.Jobicy.Statuses(new() { [closing.ExternalId] = PostingStatus.Closed, [open.ExternalId] = PostingStatus.Open });

        await StatusPassAsync(minutesPastHour: 5);
        _api.Clock.Advance(TimeSpan.FromHours(2));

        (await PostingAsync(closing.Company)).ClosedBy.Should().Be(ClosureReason.Source);
        Companies(await Client.RunOkAsync(profile.Id)).Should().ContainSingle()
            .Which.Should().Be(open.Company, "una cerrada por su fuente no aparece aunque la respuesta nueva la traiga");
    }

    [Fact]
    public async Task JOB_016_unknown_status_does_not_close()
    {
        ProfileDetail profile = await CreateProfileAsync("jobicy");
        JobPosting posting = Offer("jobicy", Company());
        _api.Jobicy.Returns(posting);
        await Client.RunOkAsync(profile.Id);
        _api.Jobicy.Statuses(new() { [posting.ExternalId] = PostingStatus.Unknown });

        await StatusPassAsync(minutesPastHour: 5);

        (await PostingAsync(posting.Company)).ClosedAt.Should().BeNull("desconocido no es cierre");
    }

    [Fact]
    public async Task JOB_016_status_pass_runs_hourly_in_batches_off_minute_zero()
    {
        ProfileDetail profile = await CreateProfileAsync("jobicy");
        _api.Jobicy.Returns(Offer("jobicy", Company()), Offer("jobicy", Company()), Offer("jobicy", Company()));
        await Client.RunOkAsync(profile.Id);
        await StatusPassAsync(minutesPastHour: 5); // deja una pasada reciente de otros tests atrás
        _api.Clock.Advance(TimeSpan.FromHours(2));
        _api.Jobicy.StatusBatches.Clear();

        await StatusPassAsync(minutesPastHour: 0);
        _api.Jobicy.StatusBatches.Should().BeEmpty("nunca en el minuto 00");

        await StatusPassAsync(minutesPastHour: 7);
        _api.Jobicy.StatusBatches.Should().HaveCountGreaterThanOrEqualTo(2, "tres ofertas en lotes de 2");
        _api.Jobicy.StatusBatches.Should().AllSatisfy(b => b.Count.Should().BeLessThanOrEqualTo(2));
        int afterFirst = _api.Jobicy.StatusBatches.Count;

        await StatusPassAsync(minutesPastHour: 40);
        _api.Jobicy.StatusBatches.Should().HaveCount(afterFirst, "una pasada por hora como máximo");
    }

    [Fact]
    public async Task JOB_016_missing_from_complete_remotive_response_closes()
    {
        ProfileDetail profile = await CreateProfileAsync("remotive");
        JobPosting stays = Offer("remotive", Company()), leaves = Offer("remotive", Company());
        _api.Remotive.Returns(stays, leaves);
        RunDetail first = await Client.RunOkAsync(profile.Id);
        _api.Remotive.Returns(stays);
        _api.Clock.Advance(TimeSpan.FromHours(7));

        await Client.RunOkAsync(profile.Id);

        (await PostingAsync(leaves.Company)).ClosedBy.Should().Be(ClosureReason.Absent);
        (await PostingAsync(stays.Company)).ClosedAt.Should().BeNull();
        RunDetail again = (await Client.GetFromJsonAsync<RunDetail>($"/api/runs/{first.Run.Id}", ProfileJson.Options, Ct))!;
        again.Results.Single(r => r.Postings[0].Company == leaves.Company).Closed.Should().BeTrue();
    }

    [Fact]
    public async Task JOB_016_missing_from_partial_or_other_feeds_does_not_close()
    {
        ProfileDetail profile = await CreateProfileAsync("himalayas", "remotive");
        JobPosting himalayas = Offer("himalayas", Company()), remotive = Offer("remotive", Company());
        _api.Himalayas.Returns(himalayas);
        _api.Remotive.Returns(remotive);
        await Client.RunOkAsync(profile.Id);
        _api.Himalayas.Returns();
        _api.Remotive.Fails(); // sin respuesta nueva y válida no se infiere nada
        _api.Clock.Advance(TimeSpan.FromHours(7));

        await Client.RunOkAsync(profile.Id);

        (await PostingAsync(himalayas.Company)).ClosedAt.Should().BeNull("faltar en una búsqueda por palabra clave no prueba el cierre");
        (await PostingAsync(remotive.Company)).ClosedAt.Should().BeNull("una respuesta fallida no es un listado completo");
    }

    [Fact]
    public async Task JOB_016_closed_posting_reopens_when_the_source_returns_it_open()
    {
        ProfileDetail profile = await CreateProfileAsync("remotive");
        JobPosting comes_back = Offer("remotive", Company());
        _api.Remotive.Returns(comes_back);
        await Client.RunOkAsync(profile.Id);
        _api.Remotive.Returns();
        _api.Clock.Advance(TimeSpan.FromHours(7));
        await Client.RunOkAsync(profile.Id);
        (await PostingAsync(comes_back.Company)).ClosedBy.Should().Be(ClosureReason.Absent);

        _api.Remotive.Returns(comes_back);
        _api.Clock.Advance(TimeSpan.FromHours(7));
        RunDetail run = await Client.RunOkAsync(profile.Id);

        Companies(run).Should().Equal(comes_back.Company);
        (await PostingAsync(comes_back.Company)).ClosedAt.Should().BeNull();
    }

    // ---------- ayudas ----------

    private async Task<BlockedCompanyItem> BlockAsync(string company)
    {
        using HttpResponseMessage response = await Client.PostAsJsonAsync("/api/blocked-companies", new BlockCompanyRequest(company), ProfileJson.Options, Ct);
        response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<BlockedCompanyItem>(ProfileJson.Options, Ct))!;
    }

    private async Task<HiddenGroupItem> HideAsync(Guid groupId, string? reason)
    {
        using HttpResponseMessage response = await Client.PostAsJsonAsync("/api/hidden-groups", new HideGroupRequest(groupId, reason), ProfileJson.Options, Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<HiddenGroupItem>(ProfileJson.Options, Ct))!;
    }

    private async Task<StoredPosting> PostingAsync(JobPosting posting) => await PostingAsync(posting.Company);

    private async Task<StoredPosting> PostingAsync(string company)
    {
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        string key = JobFinder.Modules.Jobs.Matching.JobGrouping.CompanyTitleKey(company, "Senior .NET Developer");
        return await db.JobPostings.AsNoTracking().SingleAsync(p => p.CompanyTitleKey == key, Ct);
    }

    /// <summary>Corre la pasada de estado con el reloj en el minuto pedido de la hora actual o la siguiente.</summary>
    private async Task StatusPassAsync(int minutesPastHour)
    {
        DateTimeOffset now = NowUtc;
        int delta = minutesPastHour - now.Minute;
        _api.Clock.Advance(TimeSpan.FromMinutes(delta >= 0 ? delta : delta + 60));
        using IServiceScope scope = _api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PostingStatusCheck>().RunAsync(Ct);
    }
}
