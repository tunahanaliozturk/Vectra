using Vectra.Vector.Search;

namespace Vectra.Vector.Reranking;

/// <summary>
/// A baseline reranker that normalizes scores to the [0, 1] range using min-max scaling
/// and re-sorts results by descending normalized score. Serves as the default implementation
/// and a placeholder for more sophisticated strategies (e.g. cross-encoder models).
/// </summary>
public sealed class ScoreBasedReranker : IReranker
{
    /// <inheritdoc />
    public Task<IReadOnlyList<SearchResult>> RerankAsync(
        string query,
        IReadOnlyList<SearchResult> results,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(results);

        if (results.Count == 0)
        {
            return Task.FromResult<IReadOnlyList<SearchResult>>(Array.Empty<SearchResult>());
        }

        // Apply min-max normalization so scores are comparable across search methods.
        var minScore = double.MaxValue;
        var maxScore = double.MinValue;

        foreach (var result in results)
        {
            if (result.Score < minScore)
            {
                minScore = result.Score;
            }

            if (result.Score > maxScore)
            {
                maxScore = result.Score;
            }
        }

        var range = maxScore - minScore;

        var normalized = results
            .Select(r => r with
            {
                Score = range > 0.0
                    ? (r.Score - minScore) / range
                    : 1.0 // All scores are identical — treat them as equally relevant.
            })
            .OrderByDescending(r => r.Score)
            .Select((r, index) => r with { Rank = index + 1 })
            .ToList();

        return Task.FromResult<IReadOnlyList<SearchResult>>(normalized);
    }
}
