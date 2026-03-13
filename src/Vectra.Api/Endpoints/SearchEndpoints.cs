using MediatR;
using Vectra.Application.DTOs;
using Vectra.Application.Queries;

namespace Vectra.Api.Endpoints;

/// <summary>
/// Maps search endpoints for semantic, hybrid, and similar-document queries.
/// </summary>
public static class SearchEndpoints
{
    /// <summary>
    /// Request body for finding documents similar to an existing document.
    /// </summary>
    public sealed record SimilarDocumentsRequest(Guid DocumentId, int TopK = 10);

    /// <summary>
    /// Registers search endpoints under /api/search.
    /// </summary>
    public static RouteGroupBuilder MapSearchEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/search")
            .WithTags("Search");

        group.MapPost("/semantic", async (SearchRequestDto request, IMediator mediator, CancellationToken ct) =>
        {
            var query = new SemanticSearchQuery(
                request.Query,
                request.TopK,
                request.DistanceMetric);

            var results = await mediator.Send(query, ct);

            return Results.Ok(results);
        })
        .WithName("SemanticSearch")
        .WithSummary("Perform a semantic vector search")
        .Produces<IReadOnlyList<SearchResultDto>>();

        group.MapPost("/hybrid", async (HybridSearchRequestDto request, IMediator mediator, CancellationToken ct) =>
        {
            var query = new HybridSearchQuery(
                request.Query,
                request.Keyword,
                request.TopK,
                request.SemanticWeight);

            var results = await mediator.Send(query, ct);

            return Results.Ok(results);
        })
        .WithName("HybridSearch")
        .WithSummary("Perform a hybrid semantic + keyword search")
        .Produces<IReadOnlyList<SearchResultDto>>();

        group.MapPost("/similar", async (SimilarDocumentsRequest request, IMediator mediator, CancellationToken ct) =>
        {
            var query = new SimilarDocumentsQuery(
                request.DocumentId,
                request.TopK);

            var results = await mediator.Send(query, ct);

            return Results.Ok(results);
        })
        .WithName("SimilarDocuments")
        .WithSummary("Find documents similar to an existing document")
        .Produces<IReadOnlyList<SearchResultDto>>();

        return group;
    }
}
