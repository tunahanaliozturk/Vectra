using Vectra.Domain.Entities;
using Vectra.Domain.Enums;

namespace Vectra.Domain.Abstractions;

/// <summary>
/// Persistence contract for vector similarity search operations against the document store.
/// </summary>
public interface IVectorSearchRepository
{
    /// <summary>
    /// Performs a pure semantic search by comparing the query vector against stored embeddings.
    /// </summary>
    /// <param name="queryVector">The embedding of the search query.</param>
    /// <param name="topK">Maximum number of results to return.</param>
    /// <param name="metric">The distance function used to rank results.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Documents ordered by descending similarity, paired with their scores.</returns>
    Task<IReadOnlyList<(Document Document, double Score)>> SearchByVectorAsync(
        float[] queryVector,
        int topK,
        DistanceMetric metric,
        CancellationToken ct);

    /// <summary>
    /// Performs a hybrid search combining vector similarity with keyword matching.
    /// </summary>
    /// <param name="queryVector">The embedding of the search query.</param>
    /// <param name="keyword">The keyword or phrase used for full-text matching.</param>
    /// <param name="topK">Maximum number of results to return.</param>
    /// <param name="semanticWeight">
    /// Weight given to the semantic (vector) component in the range [0, 1].
    /// The keyword component receives a weight of <c>1 - semanticWeight</c>.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    Task<IReadOnlyList<(Document Document, double Score)>> HybridSearchAsync(
        float[] queryVector,
        string keyword,
        int topK,
        double semanticWeight,
        CancellationToken ct);

    /// <summary>
    /// Finds documents most similar to an existing document identified by <paramref name="documentId"/>.
    /// </summary>
    Task<IReadOnlyList<(Document Document, double Score)>> FindSimilarAsync(
        Guid documentId,
        int topK,
        CancellationToken ct);
}
