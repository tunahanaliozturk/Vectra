using MediatR;
using Vectra.Application.Commands;

namespace Vectra.Api.Endpoints;

/// <summary>
/// Maps document management endpoints for indexing and deleting documents.
/// </summary>
public static class DocumentEndpoints
{
    /// <summary>
    /// Request body for indexing a single document.
    /// </summary>
    public sealed record IndexDocumentRequest(
        string Title,
        string Content,
        string? Source,
        Dictionary<string, string>? Metadata);

    /// <summary>
    /// Request body for indexing a batch of documents.
    /// </summary>
    public sealed record IndexDocumentBatchRequest(
        IReadOnlyList<IndexDocumentRequest> Items);

    /// <summary>
    /// Registers document endpoints under /api/documents.
    /// </summary>
    public static RouteGroupBuilder MapDocumentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/documents")
            .WithTags("Documents");

        group.MapPost("/", async (IndexDocumentRequest request, IMediator mediator, CancellationToken ct) =>
        {
            var command = new IndexDocumentCommand(
                request.Title,
                request.Content,
                request.Source,
                request.Metadata);

            var id = await mediator.Send(command, ct);

            return Results.Created($"/api/documents/{id}", new { id });
        })
        .WithName("IndexDocument")
        .WithSummary("Index a single document")
        .Produces<object>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        group.MapPost("/batch", async (IndexDocumentBatchRequest request, IMediator mediator, CancellationToken ct) =>
        {
            var items = request.Items
                .Select(i => new IndexDocumentBatchCommand.Item(
                    i.Title,
                    i.Content,
                    i.Source,
                    i.Metadata))
                .ToList();

            var command = new IndexDocumentBatchCommand(items);
            var ids = await mediator.Send(command, ct);

            return Results.Created("/api/documents/batch", new { ids });
        })
        .WithName("IndexDocumentBatch")
        .WithSummary("Index a batch of documents")
        .Produces<object>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        group.MapDelete("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var deleted = await mediator.Send(new DeleteDocumentCommand(id), ct);

            return deleted
                ? Results.NoContent()
                : Results.NotFound(new { message = $"Document {id} not found." });
        })
        .WithName("DeleteDocument")
        .WithSummary("Delete a document by ID")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return group;
    }
}
