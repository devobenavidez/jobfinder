using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JobFinder.Modules.Tests.Infrastructure;

/// <summary>Host de la API en proceso, apuntando a la cadena de conexión que se le indique.</summary>
internal sealed class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:JobFinder", connectionString);
    }
}
