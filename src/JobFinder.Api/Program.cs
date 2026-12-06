using JobFinder.Modules.Health;
using JobFinder.Persistence;
using JobFinder.Sources;
using Scalar.AspNetCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("JobFinder")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:JobFinder en la configuración.");

builder.Services.AddJobFinderPersistence(connectionString);
builder.Services.AddJobSources(builder.Configuration);
builder.Services.AddProblemDetails();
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

await app.RunAsync();

/// <summary>Punto de entrada; parcial y público para WebApplicationFactory en los tests.</summary>
public partial class Program;
