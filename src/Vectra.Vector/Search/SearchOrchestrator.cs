using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Domain.Enums;

namespace Vectra.Vector.Search;

/// <summary>
/// High-level search orchestrator that coordinates embedding generation with
/// vector search repository operations and maps raw results into <see cref="SearchResult"/> records.
/// </summary>
public sealed class SearchOrchestrator
{
    private readonly IEmbeddingProvider _embeddingProvider;
    private readonly IVectorSearchRepository _vectorSearchRepository;

    public SearchOrchestrator(
        IEmbeddingProvider embeddingProvider,
        IVectorSearchRepository vectorSearchRepository)
    {
        _embeddingProvider = embeddingProvider ?? throw new ArgumentNullException(nameof(embeddingProvider));
        _vectorSearchRepository = vectorSearchRepository ?? throw new ArgumentNullException(nameof(vectorSearchRepository));
    }

    /// <summary>
    /// Performs a pure semantic search: embeds the query, then retrieves the top-K
    /// most similar documents using the specified distance metric.
    /// </summary>
    /// <param name="query">The natural language search query.</param>
    /// <param name="topK">Maximum number of results to return.</param>
    /// <param name="metric">The distance function used to rank results.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Search results ordered by descending relevance.</returns>
    public async Task<IReadOnlyList<SearchResult>> SemanticSearchAsync(
        string query,
        int topK,
        DistanceMetric metric,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ValidateTopK(topK);

        var queryVector = await _embeddingProvider
            .GenerateEmbeddingAsync(query, ct)
            .ConfigureAwait(false);

        var results = await _vectorSearchRepository
            .SearchByVectorAsync(queryVector, topK, metric, ct)
            .ConfigureAwait(false);

        return MapToSearchResults(results);
    }

    /// <summary>
    /// Performs a hybrid search that combines vector similarity with keyword matching.
    /// </summary>
    /// <param name="query">The natural language search query (used for embedding generation).</param>
    /// <param name="keyword">The keyword or phrase used for full-text matching.</param>
    /// <param name="topK">Maximum number of results to return.</param>
    /// <param name="semanticWeight">
    /// Weight given to the semantic component in [0, 1]. The keyword component receives 1 - semanticWeight.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Search results ordered by combined relevance.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="semanticWeight"/> is outside [0, 1].
    /// </exception>
    public async Task<IReadOnlyList<SearchResult>> HybridSearchAsync(
        string query,
        string keyword,
        int topK,
        double semanticWeight,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyword);
        ValidateTopK(topK);

        if (semanticWeight < 0.0 || semanticWeight > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(semanticWeight),
                semanticWeight,
                "Semantic weight must be between 0 and 1.");
        }

        var queryVector = await _embeddingProvider
            .GenerateEmbeddingAsync(query, ct)
            .ConfigureAwait(false);

        var results = await _vectorSearchRepository
            .HybridSearchAsync(queryVector, keyword, topK, semanticWeight, ct)
            .ConfigureAwait(false);

        return MapToSearchResults(results);
    }

    /// <summary>
    /// Finds documents that are most similar to an existing document identified by its ID.
    /// Delegates directly to the repository without needing to generate a new embedding.
    /// </summary>
    /// <param name="documentId">The identifier of the reference document.</param>
    /// <param name="topK">Maximum number of similar documents to return.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Similar documents ordered by descending relevance.</returns>
    public async Task<IReadOnlyList<SearchResult>> SimilarDocumentsAsync(
        Guid documentId,
        int topK,
        CancellationToken ct)
    {
        ValidateTopK(topK);

        var results = await _vectorSearchRepository
            .FindSimilarAsync(documentId, topK, ct)
            .ConfigureAwait(false);

        return MapToSearchResults(results);
    }

    /// <summary>
    /// Maps raw repository results to <see cref="SearchResult"/> records with one-based ranking.
    /// </summary>
    private static IReadOnlyList<SearchResult> MapToSearchResults(
        IReadOnlyList<(Document Document, double Score)> results)
    {
        if (results.Count == 0)
        {
            return Array.Empty<SearchResult>();
        }

        var mapped = new SearchResult[results.Count];

        for (var i = 0; i < results.Count; i++)
        {
            var (document, score) = results[i];

            mapped[i] = new SearchResult(
                DocumentId: document.Id,
                Title: document.Title,
                Content: document.Content,
                Score: score,
                Rank: i + 1,
                Source: document.Source,
                Metadata: document.Metadata);
        }

        return mapped;
    }

    private static void ValidateTopK(int topK)
    {
        if (topK <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(topK),
                topK,
                "TopK must be a positive integer.");
        }
    }
}
