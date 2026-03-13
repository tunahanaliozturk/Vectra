using System.ComponentModel.DataAnnotations;

namespace Vectra.Infrastructure.Caching;

/// <summary>
/// Configuration options for infrastructure-level caching.
/// Bound from the "Cache" configuration section.
/// </summary>
public sealed class CacheOptions
{
    /// <summary>
    /// The configuration section key.
    /// </summary>
    public const string SectionName = "Cache";

    /// <summary>
    /// How long embedding results are cached, in minutes.
    /// </summary>
    [Range(1, 10080)]
    public int EmbeddingCacheDurationMinutes { get; set; } = 60;
}
