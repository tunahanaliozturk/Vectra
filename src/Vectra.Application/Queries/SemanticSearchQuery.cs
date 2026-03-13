using MediatR;
using Vectra.Application.DTOs;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Enums;

namespace Vectra.Application.Queries;

/// <summary>
/// Performs a pure semantic (vector) search against the document store.
/// </summary>
public sealed record SemanticSearchQuery(
    string Query,
    int TopK = 10,
    DistanceMetric DistanceMetric = DistanceMetric.Cosine) : IRequest<IReadOnlyList<SearchResultDto>>
{
    internal sealed class Handler(
        IVectorSearchRepository searchRepository,
        IEmbeddingProvider embeddingProvider) : IRequestHandler<SemanticSearchQuery, IReadOnlyList<SearchResultDto>>
    {
        public async Task<IReadOnlyList<SearchResultDto>> Handle(
            SemanticSearchQuery request,
            CancellationToken cancellationToken)
        {
            var queryVector = await embeddingProvider.GenerateEmbeddingAsync(
                request.Query,
                cancellationToken);

            var results = await searchRepository.SearchByVectorAsync(
                queryVector,
                request.TopK,
                request.DistanceMetric,
                cancellationToken);

            return results
                .Select((r, index) => SearchResultDto.FromTuple(r, rank: index + 1))
                .ToList()
                .AsReadOnly();
        }
    }
}
