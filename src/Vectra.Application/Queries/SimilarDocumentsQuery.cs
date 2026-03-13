using MediatR;
using Vectra.Application.DTOs;
using Vectra.Domain.Abstractions;

namespace Vectra.Application.Queries;

/// <summary>
/// Finds documents most similar to an existing document identified by its ID.
/// </summary>
public sealed record SimilarDocumentsQuery(
    Guid DocumentId,
    int TopK = 10) : IRequest<IReadOnlyList<SearchResultDto>>
{
    internal sealed class Handler(
        IVectorSearchRepository searchRepository) : IRequestHandler<SimilarDocumentsQuery, IReadOnlyList<SearchResultDto>>
    {
        public async Task<IReadOnlyList<SearchResultDto>> Handle(
            SimilarDocumentsQuery request,
            CancellationToken cancellationToken)
        {
            var results = await searchRepository.FindSimilarAsync(
                request.DocumentId,
                request.TopK,
                cancellationToken);

            return results
                .Select((r, index) => SearchResultDto.FromTuple(r, rank: index + 1))
                .ToList()
                .AsReadOnly();
        }
    }
}
