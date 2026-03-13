namespace Vectra.Domain.Abstractions;

/// <summary>
/// Contract for generating dense vector embeddings from text.
/// Implementations may call external APIs (e.g. OpenAI, Cohere) or local models.
/// </summary>
public interface IEmbeddingProvider
{
    /// <summary>
    /// The fixed dimensionality of vectors produced by this provider.
    /// </summary>
    int Dimensions { get; }

    /// <summary>
    /// Generates a single embedding vector for the given text.
    /// </summary>
    Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct);

    /// <summary>
    /// Generates embeddings for a batch of texts in a single call, preserving input order.
    /// </summary>
    Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(IReadOnlyList<string> texts, CancellationToken ct);
}
