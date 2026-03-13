namespace Vectra.Application.DTOs;

/// <summary>
/// Parameters for a hybrid search combining semantic similarity and keyword matching.
/// </summary>
public sealed record HybridSearchRequestDto(
    string Query,
    string Keyword,
    int TopK = 10,
    double SemanticWeight = 0.7);
