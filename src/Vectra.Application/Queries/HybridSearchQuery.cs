using MediatR;
using Vectra.Application.DTOs;
using Vectra.Domain.Abstractions;

namespace Vectra.Application.Queries;

/// <summary>
/// Performs a hybrid search combining semantic similarity with keyword matching.
/// </summary>
public sealed record HybridSearchQuery(
    string Query,
    string Keyword,
    int TopK = 10,
    double SemanticWeight = 0.7) : IRequest<IReadOnlyList<SearchResultDto>>
{
    internal sealed class Handler(
        IVectorSearchRepository searchRepository,
        IEmbeddingProvider embeddingProvider) : IRequestHandler<HybridSearchQuery, IReadOnlyList<SearchResultDto>>
    {
        public async Task<IReadOnlyList<SearchResultDto>> Handle(
            HybridSearchQuery request,
            CancellationToken cancellationToken)
        {
            var queryVector = await embeddingProvider.GenerateEmbeddingAsync(
                request.Query,
                cancellationToken);

            var results = await searchRepository.HybridSearchAsync(
                queryVector,
                request.Keyword,
                request.TopK,
                request.SemanticWeight,
                cancellationToken);

            return results
                .Select((r, index) => SearchResultDto.FromTuple(r, rank: index + 1))
                .ToList()
                .AsReadOnly();
        }
    }
}
