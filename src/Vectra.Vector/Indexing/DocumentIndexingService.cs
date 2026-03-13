using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Infrastructure.Text;

namespace Vectra.Vector.Indexing;

/// <summary>
/// Orchestrates the document indexing pipeline: text chunking, embedding generation,
/// and persistence. This is the primary entry point for ingesting documents into
/// the vector store.
/// </summary>
public sealed class DocumentIndexingService
{
    private readonly IEmbeddingProvider _embeddingProvider;
    private readonly IDocumentRepository _documentRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DocumentIndexingService(
        IEmbeddingProvider embeddingProvider,
        IDocumentRepository documentRepository,
        IUnitOfWork unitOfWork)
    {
        _embeddingProvider = embeddingProvider ?? throw new ArgumentNullException(nameof(embeddingProvider));
        _documentRepository = documentRepository ?? throw new ArgumentNullException(nameof(documentRepository));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    /// <summary>
    /// Indexes a single document by generating its embedding and persisting it.
    /// </summary>
    /// <param name="title">The document title.</param>
    /// <param name="content">The full text content to embed.</param>
    /// <param name="source">Optional origin URI or label.</param>
    /// <param name="metadata">Optional key-value metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The unique identifier of the newly created document.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="content"/> is null or whitespace.</exception>
    public async Task<Guid> IndexAsync(
        string title,
        string content,
        string? source,
        Dictionary<string, string>? metadata,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        var embedding = await _embeddingProvider.GenerateEmbeddingAsync(content, ct).ConfigureAwait(false);
        var now = DateTime.UtcNow;

        var document = new Document
        {
            Id = Guid.NewGuid(),
            Title = title ?? string.Empty,
            Content = content,
            Embedding = embedding,
            Source = source,
            Metadata = metadata ?? new Dictionary<string, string>(),
            CreatedAtUtc = now
        };

        await _documentRepository.AddAsync(document, ct).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

        return document.Id;
    }

    /// <summary>
    /// Indexes a document by splitting it into overlapping chunks, generating embeddings
    /// for each chunk in batch, and persisting a parent document with its child chunks.
    /// </summary>
    /// <param name="title">The document title.</param>
    /// <param name="content">The full text content to chunk and embed.</param>
    /// <param name="source">Optional origin URI or label.</param>
    /// <param name="metadata">Optional key-value metadata (applied to parent and all chunks).</param>
    /// <param name="chunkSize">Maximum characters per chunk.</param>
    /// <param name="overlap">Number of overlapping characters between consecutive chunks.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// An ordered list of document identifiers: the parent document ID at index 0,
    /// followed by chunk document IDs in chunk order.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="content"/> is null or whitespace.</exception>
    public async Task<IReadOnlyList<Guid>> IndexWithChunkingAsync(
        string title,
        string content,
        string? source,
        Dictionary<string, string>? metadata,
        int chunkSize,
        int overlap,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        var chunks = TextChunker.ChunkText(content, chunkSize, overlap);
        var now = DateTime.UtcNow;
        var sharedMetadata = metadata ?? new Dictionary<string, string>();

        // Create the parent document without an embedding — it represents the full document.
        var parentDocument = new Document
        {
            Id = Guid.NewGuid(),
            Title = title ?? string.Empty,
            Content = content,
            Embedding = null,
            Source = source,
            Metadata = new Dictionary<string, string>(sharedMetadata),
            CreatedAtUtc = now
        };

        // Generate embeddings for all chunks in a single batch call.
        var embeddings = await _embeddingProvider
            .GenerateEmbeddingsAsync(chunks, ct)
            .ConfigureAwait(false);

        // Build chunk documents, each linked to the parent.
        var chunkDocuments = new List<Document>(chunks.Count);

        for (var i = 0; i < chunks.Count; i++)
        {
            chunkDocuments.Add(new Document
            {
                Id = Guid.NewGuid(),
                Title = $"{title ?? string.Empty} [Chunk {i}]",
                Content = chunks[i],
                Embedding = embeddings[i],
                Source = source,
                Metadata = new Dictionary<string, string>(sharedMetadata),
                CreatedAtUtc = now,
                ChunkIndex = i,
                ParentDocumentId = parentDocument.Id
            });
        }

        // Persist parent and all chunks in a single transaction.
        await _documentRepository.AddAsync(parentDocument, ct).ConfigureAwait(false);
        await _documentRepository.AddRangeAsync(chunkDocuments, ct).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

        var ids = new List<Guid>(1 + chunkDocuments.Count) { parentDocument.Id };
        ids.AddRange(chunkDocuments.Select(d => d.Id));

        return ids;
    }

    /// <summary>
    /// Indexes multiple documents in batch by generating all embeddings in a single call
    /// and persisting them together.
    /// </summary>
    /// <param name="items">The documents to index.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An ordered list of document identifiers matching the input order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when any item has null or whitespace content.</exception>
    public async Task<IReadOnlyList<Guid>> BatchIndexAsync(
        IReadOnlyList<(string Title, string Content, string? Source, Dictionary<string, string>? Metadata)> items,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(items);

        if (items.Count == 0)
        {
            return Array.Empty<Guid>();
        }

        var texts = new List<string>(items.Count);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Content))
            {
                throw new ArgumentException(
                    $"Document '{item.Title}' has null or whitespace content.",
                    nameof(items));
            }

            texts.Add(item.Content);
        }

        // Single batch embedding call for all documents.
        var embeddings = await _embeddingProvider
            .GenerateEmbeddingsAsync(texts, ct)
            .ConfigureAwait(false);

        var now = DateTime.UtcNow;
        var documents = new List<Document>(items.Count);

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];

            documents.Add(new Document
            {
                Id = Guid.NewGuid(),
                Title = item.Title ?? string.Empty,
                Content = item.Content,
                Embedding = embeddings[i],
                Source = item.Source,
                Metadata = item.Metadata ?? new Dictionary<string, string>(),
                CreatedAtUtc = now
            });
        }

        await _documentRepository.AddRangeAsync(documents, ct).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(ct).ConfigureAwait(false);

        return documents.Select(d => d.Id).ToList();
    }
}
