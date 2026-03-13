using System.ComponentModel.DataAnnotations;

namespace Vectra.Infrastructure.Embeddings;

/// <summary>
/// Configuration options for the embedding provider.
/// Bound from the "Embedding" configuration section.
/// </summary>
public sealed class EmbeddingProviderOptions
{
    /// <summary>
    /// The configuration section key.
    /// </summary>
    public const string SectionName = "Embedding";

    /// <summary>
    /// Which provider to use: "openai" or "local".
    /// </summary>
    public string Provider { get; set; } = "openai";

    /// <summary>
    /// API key for the remote embedding provider.
    /// Required when <see cref="Provider"/> is "openai".
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Model identifier (e.g. "text-embedding-3-small", "text-embedding-3-large").
    /// </summary>
    public string ModelName { get; set; } = "text-embedding-3-small";

    /// <summary>
    /// The dimensionality of the embedding vectors produced.
    /// </summary>
    [Range(1, 8192)]
    public int Dimensions { get; set; } = 1536;

    /// <summary>
    /// Optional base URL override. When null, defaults to the provider's standard endpoint.
    /// Useful for proxies or Azure OpenAI deployments.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Maximum number of texts to send in a single API batch request.
    /// </summary>
    [Range(1, 2048)]
    public int MaxBatchSize { get; set; } = 100;
}
