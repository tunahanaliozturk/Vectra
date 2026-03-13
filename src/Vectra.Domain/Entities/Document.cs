namespace Vectra.Domain.Entities;

/// <summary>
/// Represents a document stored in the vector database, optionally chunked
/// from a larger parent document.
/// </summary>
public class Document
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// The dense vector embedding produced by an <see cref="Abstractions.IEmbeddingProvider"/>.
    /// Null when the document has not yet been embedded.
    /// </summary>
    public float[]? Embedding { get; set; }

    /// <summary>
    /// An optional URI or label identifying where this document originated.
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// Arbitrary key-value metadata attached to the document (e.g. author, language, tags).
    /// </summary>
    public Dictionary<string, string> Metadata { get; set; } = new();

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    /// <summary>
    /// When a document is split into chunks, this indicates the zero-based position of the chunk.
    /// Null for non-chunked documents.
    /// </summary>
    public int? ChunkIndex { get; set; }

    /// <summary>
    /// References the original document this chunk was derived from.
    /// Null for root (non-chunked) documents.
    /// </summary>
    public Guid? ParentDocumentId { get; set; }
}
