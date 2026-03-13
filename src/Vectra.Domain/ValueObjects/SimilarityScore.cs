namespace Vectra.Domain.ValueObjects;

/// <summary>
/// Immutable value object representing a ranked similarity result for a document.
/// </summary>
/// <param name="DocumentId">The identifier of the matched document.</param>
/// <param name="Score">
/// Normalized similarity score in the range [0, 1] where 1 indicates a perfect match.
/// </param>
/// <param name="Rank">One-based position in the result set.</param>
public sealed record SimilarityScore(Guid DocumentId, double Score, int Rank)
{
    /// <summary>
    /// Creates a validated <see cref="SimilarityScore"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="score"/> is outside [0, 1] or <paramref name="rank"/> is less than 1.
    /// </exception>
    public static SimilarityScore Create(Guid documentId, double score, int rank)
    {
        if (score < 0.0 || score > 1.0)
            throw new ArgumentOutOfRangeException(nameof(score), score, "Score must be between 0 and 1.");

        if (rank < 1)
            throw new ArgumentOutOfRangeException(nameof(rank), rank, "Rank must be at least 1.");

        return new SimilarityScore(documentId, score, rank);
    }
}
