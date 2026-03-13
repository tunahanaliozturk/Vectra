using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Vectra.Domain.Abstractions;

namespace Vectra.Infrastructure.Embeddings;

/// <summary>
/// A fake embedding provider for local development and testing.
/// Generates deterministic pseudo-random vectors based on the SHA-256 hash of the input text,
/// so identical inputs always produce identical embeddings.
/// </summary>
/// <remarks>
/// This provider does NOT produce semantically meaningful embeddings.
/// It is intended solely for integration testing and offline development
/// where an external API key is unavailable.
/// </remarks>
public sealed class LocalEmbeddingProvider : IEmbeddingProvider
{
    private readonly int _dimensions;

    public LocalEmbeddingProvider(IOptions<EmbeddingProviderOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _dimensions = options.Value.Dimensions;
    }

    /// <inheritdoc />
    public int Dimensions => _dimensions;

    /// <inheritdoc />
    public Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(GenerateDeterministicVector(text));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(texts);

        var results = new float[texts.Count][];

        for (var i = 0; i < texts.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            results[i] = GenerateDeterministicVector(texts[i]);
        }

        return Task.FromResult<IReadOnlyList<float[]>>(results);
    }

    /// <summary>
    /// Produces a deterministic unit-length vector from the text's SHA-256 hash.
    /// The hash bytes seed a simple linear congruential generator so we can fill
    /// arbitrarily many dimensions while remaining reproducible.
    /// </summary>
    private float[] GenerateDeterministicVector(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));

        // Seed a simple PRNG from the first 8 bytes of the hash.
        var seed = BitConverter.ToUInt64(hash, 0);
        var vector = new float[_dimensions];

        for (var i = 0; i < _dimensions; i++)
        {
            // Xorshift64* — fast, deterministic, reasonable distribution.
            seed ^= seed >> 12;
            seed ^= seed << 25;
            seed ^= seed >> 27;
            var mixed = seed * 0x2545F4914F6CDD1DUL;

            // Map to [-1, 1] range.
            vector[i] = (float)((mixed >> 11) * (1.0 / (1UL << 53))) * 2f - 1f;
        }

        // L2-normalize to unit length so cosine similarity behaves predictably.
        Normalize(vector);

        return vector;
    }

    private static void Normalize(float[] vector)
    {
        var sumOfSquares = 0.0;

        for (var i = 0; i < vector.Length; i++)
        {
            sumOfSquares += vector[i] * (double)vector[i];
        }

        var magnitude = (float)Math.Sqrt(sumOfSquares);

        if (magnitude == 0f)
        {
            return;
        }

        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] /= magnitude;
        }
    }
}
