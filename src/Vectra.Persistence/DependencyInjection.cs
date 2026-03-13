using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vectra.Domain.Abstractions;
using Vectra.Persistence.Repositories;

namespace Vectra.Persistence;

/// <summary>
/// Registers persistence-layer services (DbContext, repositories, unit of work) into the DI container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the Vectra persistence layer to the service collection.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">Application configuration containing connection strings.</param>
    /// <returns>The same <see cref="IServiceCollection"/> for chaining.</returns>
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("VectraDb")
            ?? throw new InvalidOperationException(
                "Connection string 'VectraDb' is not configured. " +
                "Add it under ConnectionStrings:VectraDb in your configuration.");

        services.AddDbContext<VectraDbContext>(options =>
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.UseVector();
                npgsqlOptions.MigrationsHistoryTable("__ef_migrations_history", "public");
                npgsqlOptions.CommandTimeout(30);
            }));

        services.AddScoped<IDocumentRepository, DocumentRepository>();
        services.AddScoped<IVectorSearchRepository, VectorSearchRepository>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<VectraDbContext>());

        return services;
    }
}
