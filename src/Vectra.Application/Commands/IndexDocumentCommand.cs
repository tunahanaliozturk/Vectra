using MediatR;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;

namespace Vectra.Application.Commands;

/// <summary>
/// Indexes a single document by generating its embedding and persisting it to the store.
/// Returns the newly created document's identifier.
/// </summary>
public sealed record IndexDocumentCommand(
    string Title,
    string Content,
    string? Source,
    Dictionary<string, string>? Metadata) : IRequest<Guid>
{
    internal sealed class Handler(
        IDocumentRepository documentRepository,
        IEmbeddingProvider embeddingProvider,
        IUnitOfWork unitOfWork) : IRequestHandler<IndexDocumentCommand, Guid>
    {
        public async Task<Guid> Handle(IndexDocumentCommand request, CancellationToken cancellationToken)
        {
            var embedding = await embeddingProvider.GenerateEmbeddingAsync(
                request.Content,
                cancellationToken);

            var document = new Document
            {
                Id = Guid.NewGuid(),
                Title = request.Title,
                Content = request.Content,
                Source = request.Source,
                Metadata = request.Metadata ?? new Dictionary<string, string>(),
                Embedding = embedding,
                CreatedAtUtc = DateTime.UtcNow
            };

            await documentRepository.AddAsync(document, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return document.Id;
        }
    }
}
