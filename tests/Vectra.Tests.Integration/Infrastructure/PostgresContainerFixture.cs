using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Vectra.Persistence;

namespace Vectra.Tests.Integration.Infrastructure;

/// <summary>
/// xUnit collection fixture that starts a single PostgreSQL + pgvector container
/// and creates the Vectra schema via EF Core EnsureCreated.
/// All tests that belong to <see cref="PostgresCollection"/> share
/// this container for the lifetime of the test run.
/// </summary>
public sealed class PostgresContainerFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container;

    public PostgresContainerFixture()
    {
        _container = new PostgreSqlBuilder("pgvector/pgvector:pg16")
            .WithDatabase("vectra_test")
            .WithUsername("vectra")
            .WithPassword("vectra_test_pw")
            .Build();
    }

    /// <summary>
    /// The ADO.NET connection string that points to the running container.
    /// Available after <see cref="InitializeAsync"/> completes.
    /// </summary>
    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        // Run EF Core migrations / EnsureCreated to set up the schema.
        var options = new DbContextOptionsBuilder<VectraDbContext>()
            .UseNpgsql(ConnectionString, o => o.UseVector())
            .Options;

        await using var db = new VectraDbContext(options);
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}

/// <summary>
/// xUnit collection definition.  All test classes decorated with
/// <c>[Collection(nameof(PostgresCollection))]</c> share a single
/// <see cref="PostgresContainerFixture"/> instance.
/// </summary>
[CollectionDefinition(nameof(PostgresCollection))]
public sealed class PostgresCollection : ICollectionFixture<PostgresContainerFixture>
{
    // Intentionally empty — CollectionDefinition carries all the metadata.
}
