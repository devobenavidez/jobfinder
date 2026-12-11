using JobFinder.Modules.AgentBridge;
using JobFinder.Modules.Applications;
using JobFinder.Modules.Health;
using JobFinder.Modules.Jobs;
using JobFinder.Modules.Profiles;
using JobFinder.Modules.Profiles.Definition;
using JobFinder.Persistence;
using JobFinder.Sources;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("JobFinder")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:JobFinder en la configuración.");

builder.Services.AddJobFinderPersistence(connectionString);
builder.Services.AddJobSources(builder.Configuration);
builder.Services.AddProblemDetails();
// Enums como texto y números estrictos: lo que exigen las definiciones de perfil (ADR-008).
builder.Services.ConfigureHttpJsonOptions(options => ProfileJson.Configure(options.SerializerOptions));
builder.Services.AddProfilesModule();
builder.Services.AddJobsModule();
builder.Services.AddAgentBridgeModule();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<JobFinderDbContext>(HealthEndpoint.DatabaseCheck);

WebApplication app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
if (app.Environment.IsDevelopment())
{
    app.MapScalarApiReference();
}

app.MapHealthEndpoint();
app.MapProfilesEndpoints();
app.MapJobsEndpoints();
app.MapApplicationsEndpoints();
app.MapAgentBridgeEndpoints();

await app.RunAsync();

/// <summary>Punto de entrada; parcial y público para WebApplicationFactory en los tests.</summary>
public partial class Program;
