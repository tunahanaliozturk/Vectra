using MediatR;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;

namespace Vectra.Application.Commands;

/// <summary>
/// Indexes a batch of documents in a single operation, generating embeddings in bulk.
/// Returns the list of newly created document identifiers in input order.
/// </summary>
public sealed record IndexDocumentBatchCommand(
    IReadOnlyList<IndexDocumentBatchCommand.Item> Items) : IRequest<IReadOnlyList<Guid>>
{
    /// <summary>
    /// Represents a single document to be indexed within a batch.
    /// </summary>
    public sealed record Item(
        string Title,
        string Content,
        string? Source,
        Dictionary<string, string>? Metadata);

    internal sealed class Handler(
        IDocumentRepository documentRepository,
        IEmbeddingProvider embeddingProvider,
        IUnitOfWork unitOfWork) : IRequestHandler<IndexDocumentBatchCommand, IReadOnlyList<Guid>>
    {
        public async Task<IReadOnlyList<Guid>> Handle(
            IndexDocumentBatchCommand request,
            CancellationToken cancellationToken)
        {
            var texts = request.Items.Select(i => i.Content).ToList();

            var embeddings = await embeddingProvider.GenerateEmbeddingsAsync(
                texts,
                cancellationToken);

            var now = DateTime.UtcNow;
            var documents = new List<Document>(request.Items.Count);

            for (var i = 0; i < request.Items.Count; i++)
            {
                var item = request.Items[i];
                documents.Add(new Document
                {
                    Id = Guid.NewGuid(),
                    Title = item.Title,
                    Content = item.Content,
                    Source = item.Source,
                    Metadata = item.Metadata ?? new Dictionary<string, string>(),
                    Embedding = embeddings[i],
                    CreatedAtUtc = now
                });
            }

            await documentRepository.AddRangeAsync(documents, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return documents.Select(d => d.Id).ToList().AsReadOnly();
        }
    }
}
