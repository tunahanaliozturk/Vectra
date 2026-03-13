using Vectra.Domain.Entities;

namespace Vectra.Application.DTOs;

/// <summary>
/// Read-only projection of a <see cref="Document"/> for API consumers.
/// </summary>
public sealed record DocumentDto(
    Guid Id,
    string Title,
    string Content,
    string? Source,
    Dictionary<string, string> Metadata,
    DateTime CreatedAtUtc,
    bool HasEmbedding,
    int? ChunkIndex,
    Guid? ParentDocumentId)
{
    /// <summary>
    /// Maps a domain <see cref="Document"/> entity to a <see cref="DocumentDto"/>.
    /// </summary>
    public static DocumentDto FromEntity(Document doc)
    {
        ArgumentNullException.ThrowIfNull(doc);

        return new DocumentDto(
            doc.Id,
            doc.Title,
            doc.Content,
            doc.Source,
            doc.Metadata,
            doc.CreatedAtUtc,
            HasEmbedding: doc.Embedding is not null,
            doc.ChunkIndex,
            doc.ParentDocumentId);
    }
}
