using Microsoft.EntityFrameworkCore;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;

namespace Vectra.Persistence.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IDocumentRepository"/> providing
/// standard CRUD operations against the documents table.
/// </summary>
internal sealed class DocumentRepository : IDocumentRepository
{
    private readonly VectraDbContext _context;

    public DocumentRepository(VectraDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc />
    public async Task<Document?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await _context.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Document>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var idList = ids.ToList();

        if (idList.Count == 0)
            return [];

        return await _context.Documents
            .AsNoTracking()
            .Where(d => idList.Contains(d.Id))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(Document document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        await _context.Documents.AddAsync(document, ct);
    }

    /// <inheritdoc />
    public async Task AddRangeAsync(IEnumerable<Document> documents, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(documents);
        await _context.Documents.AddRangeAsync(documents, ct);
    }

    /// <inheritdoc />
    public Task UpdateAsync(Document document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        _context.Documents.Update(document);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var document = await _context.Documents.FindAsync([id], ct);

        if (document is not null)
            _context.Documents.Remove(document);
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(Guid id, CancellationToken ct)
    {
        return await _context.Documents
            .AsNoTracking()
            .AnyAsync(d => d.Id == id, ct);
    }
}
