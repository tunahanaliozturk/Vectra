using Vectra.Domain.Enums;

namespace Vectra.Domain.Entities;

/// <summary>
/// Audit record capturing a search operation performed against the vector store.
/// </summary>
public class SearchQuery
{
    public Guid Id { get; set; }

    /// <summary>
    /// The raw text query submitted by the caller.
    /// </summary>
    public string QueryText { get; set; } = string.Empty;

    /// <summary>
    /// The embedding vector generated from <see cref="QueryText"/>.
    /// Null when the search type does not require an embedding (e.g. keyword-only).
    /// </summary>
    public float[]? QueryEmbedding { get; set; }

    /// <summary>
    /// The type of search that was executed.
    /// </summary>
    public SearchType SearchType { get; set; }

    /// <summary>
    /// The maximum number of results requested.
    /// </summary>
    public int TopK { get; set; }

    /// <summary>
    /// The actual number of results returned.
    /// </summary>
    public int ResultCount { get; set; }

    /// <summary>
    /// Wall-clock duration of the search in milliseconds.
    /// </summary>
    public double DurationMs { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
