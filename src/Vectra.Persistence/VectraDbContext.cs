using Microsoft.EntityFrameworkCore;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;

namespace Vectra.Persistence;

/// <summary>
/// Entity Framework Core database context for the Vectra vector search engine.
/// Configures pgvector extension and acts as the <see cref="IUnitOfWork"/> implementation.
/// </summary>
public sealed class VectraDbContext : DbContext, IUnitOfWork
{
    public VectraDbContext(DbContextOptions<VectraDbContext> options)
        : base(options)
    {
    }

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<SearchQuery> SearchQueries => Set<SearchQuery>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VectraDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }

    /// <inheritdoc />
    async Task<int> IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        return await base.SaveChangesAsync(ct);
    }
}
