using System.Net;
using JobFinder.Modules.Applications;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Modules.Tests.Jobs;
using JobFinder.Modules.Tests.Profiles;
using JobFinder.Persistence;
using JobFinder.Sources.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static JobFinder.Modules.Tests.Jobs.JobTestData;
using static JobFinder.Persistence.Applications.ApplicationStatus;

namespace JobFinder.Modules.Tests.Applications;

[Trait("Category", "Integration")]
public sealed class ApplicationsEndpointsTests : IClassFixture<JobsApiFixture>
{
    private readonly JobsApiFixture _api;

    public ApplicationsEndpointsTests(JobsApiFixture api)
    {
        _api = api;
        _api.Reset();
    }

    private HttpClient Client => _api.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private DateTimeOffset NowUtc => _api.Clock.GetUtcNow();

    private async Task<ProfileDetail> CreateProfileAsync(Func<ProfileDefinition, ProfileDefinition>? change = null)
    {
        ProfileDefinition definition = Profile() with
        {
            Name = $"Perfil {Guid.NewGuid():N}",
            Keywords = [".NET"],
            CvLabel = "CV-2026-dotnet",
        };
        return await Client.CreateOkAsync(change is null ? definition : change(definition));
    }

    /// <summary>Oferta con empresa única: no se agrupa con las de otros tests (JOB-007).</summary>
    private static JobPosting Offer(string source, string id, string company, string title = "Senior .NET Developer") =>
        Posting(title: title, company: company, source: source, id: id, applyUrl: $"https://{source}.test/jobs/{id}") with
        {
            DescriptionText = "APIs con .NET.",
            AllowedRegions = [Regions.Latam],
            Mode = WorkMode.Remote,
            Salary = new SalaryRange(4000, 6000, "USD", SalaryPeriod.Month),
        };

    private static string Company() => $"Acme {Guid.NewGuid():N}";

    private static MarkAppliedRequest Mark(RunDetail run, string sourceId, string? title = null, string? company = null)
    {
        RunResultItem item = run.Results.Single(r => r.Postings.Any(p => p.SourceId == sourceId));
        PostingLink link = item.Postings.Single(p => p.SourceId == sourceId);
        return new MarkAppliedRequest(run.Run.Id, item.GroupId, link.SourceId, link.ExternalId, title, company);
    }

    private async Task<ApplicationDetail> ManualAsync(Guid? profileId = null) =>
        await Client.ManualAsync(new ManualApplicationRequest($"Dev {Guid.NewGuid():N}", "Initech", DateOnly.FromDateTime(NowUtc.UtcDateTime), null, "LinkedIn", null, profileId, null)).OkAsync();

    [Fact]
    public async Task APP_001_mark_applied_stores_source_link_profile_version_and_cv()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        await Client.UpdateOkAsync(profile.Id, profile.Definition with { CvLabel = "CV-v2" });
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", "m1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);

        ApplicationDetail created = await Client.MarkAsync(Mark(run, "himalayas")).OkAsync();

        created.Summary.Should().BeEquivalentTo(new { Origin = Persistence.Applications.ApplicationOrigin.Search, Title = "Senior .NET Developer", Company = company, SourceName = "Fuente himalayas", Status = Applied, AppliedAt = NowUtc, ProfileId = profile.Id, Stale = false, Archived = false });
        created.SourceId.Should().Be("himalayas");
        created.ApplyUrl.Should().Be(new Uri("https://himalayas.test/jobs/m1"));
        created.ProfileVersion.Should().Be(2);
        created.CvLabel.Should().Be("CV-v2");
        created.GroupId.Should().Be(run.Results.Single().GroupId);
        created.Events.Should().ContainSingle().Which.ToStatus.Should().Be(Applied);
    }

    [Fact]
    public async Task APP_009_closed_posting_shows_notice_and_changes_nothing()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        DateTimeOffset expires = NowUtc.AddHours(1);
        _api.Himalayas.Returns(Offer("himalayas", "c1", Company()) with { ExpiresAt = expires });
        RunDetail run = await Client.RunOkAsync(profile.Id);
        ApplicationDetail applied = await Client.MarkAsync(Mark(run, "himalayas")).OkAsync();
        applied.Summary.Closed.Should().BeNull("todavía está abierta");

        _api.Clock.Advance(TimeSpan.FromHours(2));
        ApplicationDetail after = await Client.DetailAsync(applied.Summary.Id);

        after.Summary.Closed.Should().Be(new ClosedNotice("Fuente himalayas", expires));
        after.Summary.Should().BeEquivalentTo(applied.Summary, o => o.Excluding(s => s.Closed).Excluding(s => s.DaysSinceActivity),
            "cerrar la oferta no cambia estado, archivo ni reloj (APP-009)");
        after.Events.Should().HaveCount(applied.Events.Count);
        (await Client.ListAsync()).Single(a => a.Id == applied.Summary.Id).Closed.Should().Be(new ClosedNotice("Fuente himalayas", expires));
    }

    [Fact]
    public async Task APP_001_same_group_is_marked_once()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas", "jobicy"] });
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", "o1", company));
        _api.Jobicy.Returns(Offer("jobicy", "o1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        run.Results.Should().ContainSingle().Which.Postings.Should().HaveCount(2, "la misma oferta en dos fuentes es un grupo");
        ApplicationDetail first = await Client.MarkAsync(Mark(run, "himalayas")).OkAsync();

        using HttpResponseMessage otherSource = await Client.MarkAsync(Mark(run, "jobicy"));
        _api.Clock.Advance(TimeSpan.FromHours(7));
        RunDetail later = await Client.RunOkAsync(profile.Id);
        using HttpResponseMessage otherRun = await Client.MarkAsync(Mark(later, "himalayas"));

        foreach (HttpResponseMessage response in new[] { otherSource, otherRun })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            System.Text.Json.JsonElement problem = await response.ProblemAsync();
            problem.GetProperty("type").GetString().Should().Be("urn:selrole:problem:application-exists");
            problem.GetProperty("applicationId").GetGuid().Should().Be(first.Summary.Id);
        }

        (await Client.ListAsync()).Count(a => a.Company == company).Should().Be(1);
    }

    [Fact]
    public async Task APP_001_concurrent_marks_create_one_application()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", "race1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);

        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Client.MarkAsync(Mark(run, "himalayas"))));

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(3, "las otras llevan a la existente, nunca un 500");
        (await Client.ListAsync()).Count(a => a.Company == company).Should().Be(1);
        foreach (HttpResponseMessage response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task APP_001_long_source_title_and_link_are_kept_without_error()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        string company = Company();
        string title = "Senior .NET Developer " + new string('x', 400);
        string url = "https://himalayas.test/jobs/long?ref=" + new string('a', 2500);
        _api.Himalayas.Returns(Offer("himalayas", "long1", company, title) with { ApplyUrl = new Uri(url) });
        RunDetail run = await Client.RunOkAsync(profile.Id);

        ApplicationDetail application = await Client.MarkAsync(Mark(run, "himalayas")).OkAsync();

        application.Summary.Title.Should().HaveLength(300).And.StartWith("Senior .NET Developer");
        application.ApplyUrl.Should().Be(new Uri(url), "el enlace de la fuente se guarda tal cual");
        application.Content!.Title.Should().Be(title, "el snapshot conserva la oferta completa");
    }

    [Fact]
    public async Task APP_002_manual_rejects_future_date_and_long_url()
    {
        DateOnly today = DateOnly.FromDateTime(NowUtc.UtcDateTime);
        using HttpResponseMessage future = await Client.ManualAsync(new ManualApplicationRequest("Dev", "Initech", today.AddDays(2), null, null, null, null, null));
        using HttpResponseMessage longUrl = await Client.ManualAsync(new ManualApplicationRequest(
            "Dev", "Initech", today, new Uri("https://example.test/?q=" + new string('a', 2100)), null, null, null, null));

        future.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await future.ProblemAsync()).GetProperty("errors").TryGetProperty("appliedOn", out _).Should().BeTrue();
        longUrl.StatusCode.Should().Be(HttpStatusCode.BadRequest, "una URL demasiado larga es un 400, no un 500");
        (await longUrl.ProblemAsync()).GetProperty("errors").TryGetProperty("applyUrl", out _).Should().BeTrue();
    }

    [Fact]
    public async Task APP_003_manual_clock_starts_at_the_applied_date()
    {
        DateOnly appliedOn = DateOnly.FromDateTime(NowUtc.UtcDateTime).AddDays(-25);

        ApplicationDetail application = await Client.ManualAsync(new ManualApplicationRequest(
            "Dev LinkedIn", "Initech", appliedOn, null, "LinkedIn", null, null, null)).OkAsync();

        application.Summary.Stale.Should().BeTrue("se postuló hace 25 días y sin perfil N = 21");
        application.Summary.DaysSinceActivity.Should().BeGreaterThanOrEqualTo(25);
        application.Events.Should().ContainSingle().Which.At.Should().Be(NowUtc, "el historial dice cuándo se registró");
    }

    [Fact]
    public async Task APP_003_manual_date_is_midnight_in_the_user_time_zone()
    {
        // La API corre en la máquina del usuario: el día que eligió empieza a su medianoche, no a la de UTC.
        // Con medianoche UTC, en Bogotá el 1 de noviembre se mostraba como 31 de octubre.
        _api.Clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5"));
        DateOnly appliedOn = DateOnly.FromDateTime(NowUtc.UtcDateTime).AddDays(-10);

        ApplicationDetail application = await Client.ManualAsync(new ManualApplicationRequest(
            "Dev LinkedIn", "Initech", appliedOn, null, "LinkedIn", null, null, null)).OkAsync();

        application.Summary.AppliedAt.Should().Be(new DateTimeOffset(appliedOn.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(-5)));
        application.Summary.AppliedAt.ToOffset(TimeSpan.FromHours(-5)).Date.Should().Be(appliedOn.ToDateTime(TimeOnly.MinValue));
    }

    [Fact]
    public async Task APP_003_stale_days_come_from_the_current_profile_version()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { StaleAfterDays = 30 });
        ApplicationDetail application = await ManualAsync(profile.Id);
        _api.Clock.Advance(TimeSpan.FromDays(10));
        (await Client.DetailAsync(application.Summary.Id)).Summary.Stale.Should().BeFalse();

        await Client.UpdateOkAsync(profile.Id, profile.Definition with { StaleAfterDays = 7 });

        ApplicationDetail detail = await Client.DetailAsync(application.Summary.Id);
        detail.StaleAfterDays.Should().Be(7);
        detail.Summary.Stale.Should().BeTrue("cambiar N en el perfil aplica a sus postulaciones");
    }

    [Fact]
    public async Task APP_004_status_is_required()
    {
        ApplicationDetail application = await ManualAsync();

        using HttpResponseMessage response = await Client.SendJsonAsync(HttpMethod.Post, $"/api/applications/{application.Summary.Id}/status", new { note = "sin estado" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.ProblemAsync()).GetProperty("errors").TryGetProperty("status", out _).Should().BeTrue();
        (await Client.DetailAsync(application.Summary.Id)).Events.Should().HaveCount(1);
    }

    [Fact]
    public async Task APP_004_concurrent_changes_do_not_both_apply()
    {
        ApplicationDetail application = await ManualAsync();
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext stale = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        Persistence.Applications.Application loaded = await stale.Applications.SingleAsync(a => a.Id == application.Summary.Id, Ct);

        await Client.StatusAsync(application.Summary.Id, InProcess).OkAsync();
        loaded.Status = Rejected;
        Func<Task> save = () => stale.SaveChangesAsync(Ct);

        await save.Should().ThrowAsync<DbUpdateConcurrencyException>("el otro cambio ya se guardó");
        (await Client.DetailAsync(application.Summary.Id)).Summary.Status.Should().Be(InProcess);
    }

    [Fact]
    public async Task APP_005_list_filters_by_status_and_profile()
    {
        ProfileDetail profile = await CreateProfileAsync();
        ApplicationDetail withProfile = await ManualAsync(profile.Id);
        ApplicationDetail other = await ManualAsync();
        await Client.StatusAsync(other.Summary.Id, Persistence.Applications.ApplicationStatus.Offer).OkAsync();

        (await Client.ListAsync($"?profileId={profile.Id}")).Select(a => a.Id).Should().Equal(withProfile.Summary.Id);
        List<ApplicationSummary> offers = await Client.ListAsync("?status=Offer");
        offers.Select(a => a.Id).Should().Contain(other.Summary.Id).And.NotContain(withProfile.Summary.Id);
        offers.Should().OnlyContain(a => a.Status == Persistence.Applications.ApplicationStatus.Offer);
    }

    [Fact]
    public async Task APP_002_manual_application_requires_title_company_and_date()
    {
        using HttpResponseMessage missing = await Client.ManualAsync(new ManualApplicationRequest(" ", null, null, null, null, null, null, null));
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        System.Text.Json.JsonElement errors = (await missing.ProblemAsync()).GetProperty("errors");
        errors.TryGetProperty("title", out _).Should().BeTrue();
        errors.TryGetProperty("company", out _).Should().BeTrue();
        errors.TryGetProperty("appliedOn", out _).Should().BeTrue();

        ApplicationDetail created = await Client.ManualAsync(new ManualApplicationRequest(
            "Backend Dev", "Initech", new DateOnly(2026, 11, 30), null, null, null, null, null)).OkAsync();

        created.Summary.Should().BeEquivalentTo(new { Origin = Persistence.Applications.ApplicationOrigin.Manual, Title = "Backend Dev", Company = "Initech", Status = Applied, AppliedAt = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero) });
        created.GroupId.Should().BeNull();
        created.Content.Should().BeNull();
        created.ContentNotice.Should().BeNull("una postulación manual no tiene oferta que retirar");

        ApplicationDetail withExtras = await Client.ManualAsync(new ManualApplicationRequest(
            "Lead Dev", "Hooli", new DateOnly(2026, 12, 1), new Uri("https://linkedin.example/jobs/1"), "LinkedIn", "CV-x", null, "Descripción pegada")).OkAsync();
        withExtras.Summary.SourceName.Should().Be("LinkedIn");
        withExtras.CvLabel.Should().Be("CV-x");
        withExtras.Content!.Description.Should().Be("Descripción pegada");
    }

    [Fact]
    public async Task APP_003_note_or_status_change_resets_the_clock()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { StaleAfterDays = 14 });
        ApplicationDetail application = await ManualAsync(profile.Id);
        _api.Clock.Advance(TimeSpan.FromDays(15));
        (await Client.DetailAsync(application.Summary.Id)).Summary.Stale.Should().BeTrue("N = 14 y pasaron 15 días");
        (await Client.ListAsync("?stale=true")).Select(a => a.Id).Should().Contain(application.Summary.Id);

        ApplicationDetail noted = await Client.NoteAsync(application.Summary.Id, "Escribí al reclutador").OkAsync();
        noted.Summary.Stale.Should().BeFalse("una nota agregada a mano reinicia el reloj");
        noted.Summary.DaysSinceActivity.Should().Be(0);

        _api.Clock.Advance(TimeSpan.FromDays(15));
        ApplicationDetail moved = await Client.StatusAsync(application.Summary.Id, InProcess, "Primera entrevista").OkAsync();
        moved.Summary.Stale.Should().BeFalse("un cambio de estado reinicia el reloj");
        (await Client.ListAsync("?stale=true")).Select(a => a.Id).Should().NotContain(application.Summary.Id);
    }

    [Fact]
    public async Task APP_003_archive_or_edit_does_not_reset_the_clock()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { StaleAfterDays = 14 });
        ApplicationDetail application = await ManualAsync(profile.Id);
        _api.Clock.Advance(TimeSpan.FromDays(15));

        ApplicationDetail edited = await Client.PatchAsync(application.Summary.Id, new UpdateApplicationRequest("Título corregido", null, "CV-otro")).OkAsync();
        edited.Summary.Stale.Should().BeTrue("corregir datos no reinicia el reloj");
        edited.Summary.Title.Should().Be("Título corregido");
        edited.CvLabel.Should().Be("CV-otro");

        ApplicationDetail archived = await Client.PostEmptyAsync($"/api/applications/{application.Summary.Id}/archive").OkAsync();
        archived.Summary.Stale.Should().BeTrue("archivar no reinicia el reloj");
        archived.Summary.LastActivityAt.Should().Be(application.Summary.LastActivityAt);
    }

    [Fact]
    public async Task APP_003_manual_without_profile_uses_21_days()
    {
        ApplicationDetail application = await ManualAsync();
        application.StaleAfterDays.Should().Be(21);

        _api.Clock.Advance(TimeSpan.FromDays(20));
        (await Client.DetailAsync(application.Summary.Id)).Summary.Stale.Should().BeFalse();
        _api.Clock.Advance(TimeSpan.FromDays(1));
        (await Client.DetailAsync(application.Summary.Id)).Summary.Stale.Should().BeTrue();
    }

    [Fact]
    public async Task APP_004_final_state_changes_only_by_reopen()
    {
        ApplicationDetail application = await ManualAsync();
        Guid id = application.Summary.Id;
        await Client.StatusAsync(id, InProcess).OkAsync();
        ApplicationDetail rejected = await Client.StatusAsync(id, Rejected, "No siguieron").OkAsync();
        rejected.NextStatuses.Should().BeEmpty();
        rejected.CanReopen.Should().BeTrue();

        using HttpResponseMessage change = await Client.StatusAsync(id, Persistence.Applications.ApplicationStatus.Offer);
        change.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await change.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:application-transition");
        using HttpResponseMessage backwards = await Client.StatusAsync((await ManualAsync()).Summary.Id, Applied);
        backwards.StatusCode.Should().Be(HttpStatusCode.Conflict);

        ApplicationDetail reopened = await Client.PostEmptyAsync($"/api/applications/{id}/reopen").OkAsync();
        reopened.Summary.Status.Should().Be(InProcess, "Reabrir vuelve al estado anterior");
        using HttpResponseMessage reopenAgain = await Client.PostEmptyAsync($"/api/applications/{id}/reopen");
        reopenAgain.StatusCode.Should().Be(HttpStatusCode.Conflict, "solo se reabre un estado final");
    }

    [Fact]
    public async Task APP_004_history_records_each_change_with_note()
    {
        ApplicationDetail application = await ManualAsync();
        Guid id = application.Summary.Id;
        _api.Clock.Advance(TimeSpan.FromDays(1));
        await Client.StatusAsync(id, InProcess, "Llamada con RR. HH.").OkAsync();
        _api.Clock.Advance(TimeSpan.FromDays(1));
        await Client.NoteAsync(id, "Prueba técnica el lunes").OkAsync();
        _api.Clock.Advance(TimeSpan.FromDays(1));
        await Client.StatusAsync(id, Withdrawn).OkAsync();
        _api.Clock.Advance(TimeSpan.FromDays(1));
        ApplicationDetail detail = await Client.PostEmptyAsync($"/api/applications/{id}/reopen").OkAsync();

        detail.Events.Select(e => (e.Kind, e.FromStatus, e.ToStatus, e.Note)).Should().Equal(
            (Persistence.Applications.ApplicationEventKind.Created, null, Applied, null),
            (Persistence.Applications.ApplicationEventKind.Status, Applied, InProcess, "Llamada con RR. HH."),
            (Persistence.Applications.ApplicationEventKind.Note, null, null, "Prueba técnica el lunes"),
            (Persistence.Applications.ApplicationEventKind.Status, InProcess, Withdrawn, null),
            (Persistence.Applications.ApplicationEventKind.Reopen, Withdrawn, InProcess, null));
        detail.Events.Select(e => e.At).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task APP_005_archive_keeps_everything_and_hides_from_active()
    {
        ApplicationDetail application = await ManualAsync();
        Guid id = application.Summary.Id;
        await Client.StatusAsync(id, InProcess, "Entrevista").OkAsync();
        ApplicationDetail before = await Client.DetailAsync(id);

        ApplicationDetail archived = await Client.PostEmptyAsync($"/api/applications/{id}/archive").OkAsync();

        archived.Summary.Archived.Should().BeTrue();
        archived.Should().BeEquivalentTo(before, o => o.Excluding(d => d.Summary.Archived).Excluding(d => d.ArchivedAt));
        (await Client.ListAsync()).Select(a => a.Id).Should().NotContain(id);
        (await Client.ListAsync("?archived=true")).Select(a => a.Id).Should().Contain(id);

        ApplicationDetail restored = await Client.PostEmptyAsync($"/api/applications/{id}/unarchive").OkAsync();
        restored.Should().BeEquivalentTo(before);
        (await Client.ListAsync()).Select(a => a.Id).Should().Contain(id);
    }

    [Fact]
    public async Task APP_006_delete_removes_application_and_history()
    {
        ApplicationDetail application = await ManualAsync();
        Guid id = application.Summary.Id;
        await Client.NoteAsync(id, "nota").OkAsync();

        using HttpResponseMessage deleted = await Client.DeleteAsync(new Uri($"/api/applications/{id}", UriKind.Relative), Ct);

        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage gone = await Client.GetAsync(new Uri($"/api/applications/{id}", UriKind.Relative), Ct);
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await gone.ProblemAsync()).GetProperty("type").GetString().Should().Be("urn:selrole:problem:application-not-found");
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        (await db.ApplicationEvents.AnyAsync(e => e.ApplicationId == id, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task APP_006_retirement_and_staleness_never_remove_applications()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"], StaleAfterDays = 14 });
        string company = Company();
        _api.GetOnBoard.Returns(Offer("getonbrd", "keep1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        ApplicationDetail application = await Client.MarkAsync(Mark(run, "getonbrd", "Senior .NET Developer", company)).OkAsync();

        _api.Clock.Advance(TimeSpan.FromDays(30));
        using (PostingRetirementService retirement = ActivatorUtilities.CreateInstance<PostingRetirementService>(_api.Services))
        {
            await retirement.StartAsync(Ct);
            await retirement.StopAsync(Ct);
        }

        RunDetail reopened = await Client.GetOkAsync<RunDetail>($"/api/runs/{run.Run.Id}");
        reopened.Results.Should().BeEmpty("la oferta de Get on Board se retiró (JOB-011)");
        ApplicationDetail kept = await Client.DetailAsync(application.Summary.Id);
        kept.Summary.Should().BeEquivalentTo(new { Title = "Senior .NET Developer", Company = company, Status = Applied, Archived = false, Stale = true });
        kept.Events.Should().HaveCount(application.Events.Count);
        (await Client.ListAsync()).Select(a => a.Id).Should().Contain(application.Summary.Id, "Sin respuesta no archiva ni elimina");
    }

    [Fact]
    public async Task APP_007_source_without_max_age_keeps_full_snapshot()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", "full1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        ApplicationDetail application = await Client.MarkAsync(Mark(run, "himalayas")).OkAsync();

        // La oferta cambia en la fuente: la postulación conserva lo que era al aplicar.
        _api.Clock.Advance(TimeSpan.FromDays(2));
        _api.Himalayas.Returns(Offer("himalayas", "full1", company) with { DescriptionText = "Otra descripción con .NET." });
        await Client.RunOkAsync(profile.Id);

        ApplicationDetail detail = await Client.DetailAsync(application.Summary.Id);
        detail.ContentNotice.Should().BeNull();
        detail.Content.Should().BeEquivalentTo(new
        {
            Title = "Senior .NET Developer",
            Company = company,
            Description = "APIs con .NET.",
            Mode = "Remote",
            Regions = new[] { Regions.Latam },
            Salary = new SalaryRange(4000, 6000, "USD", SalaryPeriod.Month),
        });
    }

    [Fact]
    public async Task APP_007_getonbrd_keeps_only_user_confirmed_title_and_company()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"] });
        string company = Company();
        _api.GetOnBoard.Returns(Offer("getonbrd", "gob1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        run.Results.Single().Postings.Single().ContentExpires.Should().BeTrue("la web pide confirmar título y empresa");

        using HttpResponseMessage unconfirmed = await Client.MarkAsync(Mark(run, "getonbrd"));
        unconfirmed.StatusCode.Should().Be(HttpStatusCode.BadRequest, "sin título y empresa confirmados no se guarda nada de la API");

        ApplicationDetail application = await Client.MarkAsync(Mark(run, "getonbrd", "Dev .NET (editado)", "Acme confirmada")).OkAsync();

        application.Summary.Title.Should().Be("Dev .NET (editado)");
        application.Summary.Company.Should().Be("Acme confirmada");
        using IServiceScope scope = _api.Services.CreateScope();
        JobFinderDbContext db = scope.ServiceProvider.GetRequiredService<JobFinderDbContext>();
        Persistence.Applications.Application stored = await db.Applications.AsNoTracking().SingleAsync(a => a.Id == application.Summary.Id, Ct);
        stored.Snapshot.Should().BeNull("de una fuente con antigüedad máxima no se guarda su contenido");
        stored.ApplyUrl.Should().Be("https://getonbrd.test/jobs/gob1");
        (await db.ApplicationEvents.AsNoTracking().Where(e => e.ApplicationId == stored.Id).ToListAsync(Ct))
            .Should().ContainSingle().Which.Note.Should().BeNull("el historial tampoco guarda contenido de la oferta");
    }

    [Fact]
    public async Task APP_007_getonbrd_content_shown_while_current_then_notice()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["getonbrd"] });
        string company = Company();
        _api.GetOnBoard.Returns(Offer("getonbrd", "live1", company));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        ApplicationDetail application = await Client.MarkAsync(Mark(run, "getonbrd", "Senior .NET Developer", company)).OkAsync();

        application.Content!.Description.Should().Be("APIs con .NET.", "mientras la oferta está vigente se lee viva");
        application.ContentNotice.Should().BeNull();

        _api.Clock.Advance(TimeSpan.FromHours(24));
        ApplicationDetail expired = await Client.DetailAsync(application.Summary.Id);
        expired.Content.Should().BeNull("pasadas 24 h sin confirmar no se muestra, aunque el retiro no haya corrido");
        expired.ContentNotice.Should().Be("Oferta de Fuente getonbrd: contenido retirado según sus términos.");
        expired.Summary.Should().BeEquivalentTo(application.Summary, o => o.Excluding(s => s.DaysSinceActivity), "la postulación sigue intacta");
        expired.ApplyUrl.Should().Be(new Uri("https://getonbrd.test/jobs/live1"));
    }

    [Fact]
    public async Task APP_008_run_results_carry_the_group_application()
    {
        ProfileDetail profile = await CreateProfileAsync(d => d with { Sources = ["himalayas"] });
        string company = Company();
        _api.Himalayas.Returns(Offer("himalayas", "b1", company), Offer("himalayas", "b2", company, "Senior .NET Architect"));
        RunDetail run = await Client.RunOkAsync(profile.Id);
        RunResultItem applied = run.Results.Single(r => r.Postings[0].ExternalId == "b1");
        ApplicationDetail application = await Client.MarkAsync(Mark(run with { Results = [applied] }, "himalayas")).OkAsync();
        await Client.StatusAsync(application.Summary.Id, InProcess).OkAsync();

        RunDetail same = await Client.GetOkAsync<RunDetail>($"/api/runs/{run.Run.Id}");
        _api.Clock.Advance(TimeSpan.FromHours(7));
        RunDetail later = await Client.RunOkAsync(profile.Id);

        foreach (RunDetail detail in new[] { same, later })
        {
            detail.Results.Single(r => r.Postings[0].ExternalId == "b1").Application.Should().Be(new RunApplication(application.Summary.Id, InProcess));
            detail.Results.Single(r => r.Postings[0].ExternalId == "b2").Application.Should().BeNull();
        }
    }
}
