using Microsoft.Extensions.DependencyInjection;
using Vectra.Vector.Indexing;
using Vectra.Vector.Reranking;
using Vectra.Vector.Search;

namespace Vectra.Vector;

/// <summary>
/// Registers Vector layer services into the DI container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the vector indexing, search orchestration, and reranking services
    /// to the service collection.
    /// </summary>
    /// <remarks>
    /// Requires <c>IEmbeddingProvider</c>, <c>IDocumentRepository</c>,
    /// <c>IVectorSearchRepository</c>, and <c>IUnitOfWork</c> to be registered
    /// by the Infrastructure and Persistence layers.
    /// </remarks>
    public static IServiceCollection AddVector(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<DocumentIndexingService>();
        services.AddScoped<SearchOrchestrator>();
        services.AddSingleton<IReranker, ScoreBasedReranker>();

        return services;
    }
}
