using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Vectra.Domain.Abstractions;

namespace Vectra.Infrastructure.Caching;

/// <summary>
/// Decorator that caches embedding results in an <see cref="IMemoryCache"/>.
/// Each text is hashed with SHA-256 to produce a stable, fixed-length cache key.
/// </summary>
public sealed class CachedEmbeddingProvider : IEmbeddingProvider
{
    private readonly IEmbeddingProvider _inner;
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _cacheDuration;

    private const string CacheKeyPrefix = "emb:";

    public CachedEmbeddingProvider(
        IEmbeddingProvider inner,
        IMemoryCache cache,
        IOptions<CacheOptions> cacheOptions)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(cacheOptions);

        _inner = inner;
        _cache = cache;
        _cacheDuration = TimeSpan.FromMinutes(cacheOptions.Value.EmbeddingCacheDurationMinutes);
    }

    /// <inheritdoc />
    public int Dimensions => _inner.Dimensions;

    /// <inheritdoc />
    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct)
    {
        var key = BuildCacheKey(text);

        if (_cache.TryGetValue(key, out float[]? cached) && cached is not null)
        {
            return cached;
        }

        var embedding = await _inner.GenerateEmbeddingAsync(text, ct).ConfigureAwait(false);

        _cache.Set(key, embedding, _cacheDuration);

        return embedding;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(texts);

        if (texts.Count == 0)
        {
            return [];
        }

        var results = new float[texts.Count][];
        var missingIndices = new List<int>();
        var missingTexts = new List<string>();

        // Phase 1: resolve what we can from cache.
        for (var i = 0; i < texts.Count; i++)
        {
            var key = BuildCacheKey(texts[i]);

            if (_cache.TryGetValue(key, out float[]? cached) && cached is not null)
            {
                results[i] = cached;
            }
            else
            {
                missingIndices.Add(i);
                missingTexts.Add(texts[i]);
            }
        }

        // Phase 2: fetch any cache misses from the inner provider.
        if (missingTexts.Count > 0)
        {
            var freshEmbeddings = await _inner
                .GenerateEmbeddingsAsync(missingTexts, ct)
                .ConfigureAwait(false);

            for (var i = 0; i < missingIndices.Count; i++)
            {
                var embedding = freshEmbeddings[i];
                results[missingIndices[i]] = embedding;
                _cache.Set(BuildCacheKey(missingTexts[i]), embedding, _cacheDuration);
            }
        }

        return results;
    }

    private static string BuildCacheKey(string text)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return string.Concat(CacheKeyPrefix, Convert.ToHexStringLower(hash));
    }
}
