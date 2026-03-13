using Vectra.Domain.Enums;

namespace Vectra.Application.DTOs;

/// <summary>
/// Parameters for a semantic (vector-only) search request.
/// </summary>
public sealed record SearchRequestDto(
    string Query,
    int TopK = 10,
    DistanceMetric DistanceMetric = DistanceMetric.Cosine);
