using Vectra.Domain.Entities;

namespace Vectra.Application.DTOs;

/// <summary>
/// A single search result containing the matched document's key fields and its relevance score.
/// </summary>
public sealed record SearchResultDto(
    Guid DocumentId,
    string Title,
    string Content,
    double Score,
    int Rank)
{
    /// <summary>
    /// Creates a <see cref="SearchResultDto"/> from the repository tuple and a one-based rank.
    /// </summary>
    public static SearchResultDto FromTuple((Document Document, double Score) tuple, int rank)
    {
        ArgumentNullException.ThrowIfNull(tuple.Document);

        return new SearchResultDto(
            tuple.Document.Id,
            tuple.Document.Title,
            tuple.Document.Content,
            tuple.Score,
            rank);
    }
}
