using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vectra.Persistence;
using Vectra.Tests.Integration.Infrastructure;

namespace Vectra.Tests.Integration.Api;

/// <summary>
/// A customised <see cref="WebApplicationFactory{TProgram}"/> that replaces the
/// real PostgreSQL connection string with the Testcontainer one and forces
/// the "local" (hash-based) embedding provider so no external API key is needed.
/// </summary>
public sealed class VectraWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public VectraWebApplicationFactory(PostgresContainerFixture fixture)
    {
        _connectionString = fixture.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Run the host in Development so Program.cs calls EnsureCreated.
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Override only the keys we care about; everything else comes from appsettings.json.
            var overrides = new Dictionary<string, string?>
            {
                // Point EF Core at the Testcontainer database.
                ["ConnectionStrings:VectraDb"] = _connectionString,

                // Use the deterministic local provider — no API key required.
                ["Embedding:Provider"] = "local",
                ["Embedding:Dimensions"] = "128",

                // Short cache duration is fine for tests.
                ["Cache:EmbeddingCacheDurationMinutes"] = "1"
            };

            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(services =>
        {
            // Remove the DbContext registration added by Program.cs and replace it
            // with one that uses the container connection string.
            services.RemoveAll<DbContextOptions<VectraDbContext>>();

            services.AddDbContext<VectraDbContext>(options =>
                options.UseNpgsql(_connectionString, o => o.UseVector()));
        });
    }
}
