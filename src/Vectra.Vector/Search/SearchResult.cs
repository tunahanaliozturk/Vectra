namespace Vectra.Vector.Search;

/// <summary>
/// Represents a single result returned from a vector search operation,
/// containing the matched document's identity, content, and relevance scoring.
/// </summary>
/// <param name="DocumentId">The unique identifier of the matched document.</param>
/// <param name="Title">The document title.</param>
/// <param name="Content">The document content (or chunk content).</param>
/// <param name="Score">The relevance score assigned by the search or reranking step.</param>
/// <param name="Rank">One-based position in the result set.</param>
/// <param name="Source">Optional origin URI or label of the document.</param>
/// <param name="Metadata">Arbitrary key-value metadata attached to the document.</param>
public sealed record SearchResult(
    Guid DocumentId,
    string Title,
    string Content,
    double Score,
    int Rank,
    string? Source,
    IReadOnlyDictionary<string, string> Metadata);
