using MediatR;
using Vectra.Domain.Abstractions;

namespace Vectra.Application.Commands;

/// <summary>
/// Deletes a document by its identifier.
/// Returns <c>true</c> if the document existed and was deleted; <c>false</c> otherwise.
/// </summary>
public sealed record DeleteDocumentCommand(Guid Id) : IRequest<bool>
{
    internal sealed class Handler(
        IDocumentRepository documentRepository,
        IUnitOfWork unitOfWork) : IRequestHandler<DeleteDocumentCommand, bool>
    {
        public async Task<bool> Handle(DeleteDocumentCommand request, CancellationToken cancellationToken)
        {
            var exists = await documentRepository.ExistsAsync(request.Id, cancellationToken);

            if (!exists)
                return false;

            await documentRepository.DeleteAsync(request.Id, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return true;
        }
    }
}
