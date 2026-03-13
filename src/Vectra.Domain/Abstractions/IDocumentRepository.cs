using Vectra.Domain.Entities;

namespace Vectra.Domain.Abstractions;

/// <summary>
/// Persistence contract for <see cref="Document"/> aggregate root CRUD operations.
/// </summary>
public interface IDocumentRepository
{
    /// <summary>
    /// Retrieves a single document by its unique identifier.
    /// </summary>
    /// <returns>The document if found; otherwise <c>null</c>.</returns>
    Task<Document?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Retrieves multiple documents by their identifiers in a single round-trip.
    /// </summary>
    Task<IReadOnlyList<Document>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct);

    /// <summary>
    /// Persists a new document.
    /// </summary>
    Task AddAsync(Document document, CancellationToken ct);

    /// <summary>
    /// Persists a batch of new documents.
    /// </summary>
    Task AddRangeAsync(IEnumerable<Document> documents, CancellationToken ct);

    /// <summary>
    /// Updates an existing document.
    /// </summary>
    Task UpdateAsync(Document document, CancellationToken ct);

    /// <summary>
    /// Deletes a document by its unique identifier.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Returns <c>true</c> if a document with the given identifier exists.
    /// </summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);
}
