using Vectra.Vector.Search;

namespace Vectra.Vector.Reranking;

/// <summary>
/// Contract for reranking a set of search results based on relevance to the original query.
/// Implementations may apply cross-encoder models, reciprocal rank fusion,
/// or other scoring strategies to improve result ordering.
/// </summary>
public interface IReranker
{
    /// <summary>
    /// Reranks the provided search results and returns them in the new order
    /// with updated <see cref="SearchResult.Score"/> and <see cref="SearchResult.Rank"/> values.
    /// </summary>
    /// <param name="query">The original user query used for relevance scoring.</param>
    /// <param name="results">The initial result set to rerank.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A reranked, read-only list of search results.</returns>
    Task<IReadOnlyList<SearchResult>> RerankAsync(
        string query,
        IReadOnlyList<SearchResult> results,
        CancellationToken ct);
}
