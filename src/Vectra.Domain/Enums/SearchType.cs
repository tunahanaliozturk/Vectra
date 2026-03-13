namespace Vectra.Domain.Enums;

/// <summary>
/// Defines the type of search operation executed against the vector store.
/// </summary>
public enum SearchType
{
    /// <summary>
    /// Pure vector-based semantic search using embedding similarity.
    /// </summary>
    Semantic = 0,

    /// <summary>
    /// Combined vector and keyword search with configurable weighting.
    /// </summary>
    Hybrid = 1,

    /// <summary>
    /// Find documents similar to an existing document by its identifier.
    /// </summary>
    Similar = 2
}
