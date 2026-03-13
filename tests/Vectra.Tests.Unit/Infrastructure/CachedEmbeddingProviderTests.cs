using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using Vectra.Domain.Abstractions;
using Vectra.Infrastructure.Caching;

namespace Vectra.Tests.Unit.Infrastructure;

public sealed class CachedEmbeddingProviderTests : IDisposable
{
    private readonly Mock<IEmbeddingProvider> _innerMock;
    private readonly IMemoryCache _memoryCache;
    private readonly CachedEmbeddingProvider _sut;

    private static readonly float[] FakeVector = [0.1f, 0.2f, 0.3f];

    public CachedEmbeddingProviderTests()
    {
        _innerMock = new Mock<IEmbeddingProvider>(MockBehavior.Strict);
        _memoryCache = new MemoryCache(new MemoryCacheOptions());

        var cacheOptions = Options.Create(new CacheOptions { EmbeddingCacheDurationMinutes = 60 });
        _sut = new CachedEmbeddingProvider(_innerMock.Object, _memoryCache, cacheOptions);
    }

    public void Dispose() => _memoryCache.Dispose();

    // -------------------------------------------------------------------------
    // Dimensions delegated to inner provider
    // -------------------------------------------------------------------------

    [Fact]
    public void Dimensions_DelegatesToInnerProvider()
    {
        _innerMock.SetupGet(p => p.Dimensions).Returns(1536);

        _sut.Dimensions.Should().Be(1536);
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — cache miss then hit
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_CacheMiss_CallsInnerProvider()
    {
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("text", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeVector)
            .Verifiable();

        var result = await _sut.GenerateEmbeddingAsync("text", CancellationToken.None);

        result.Should().BeEquivalentTo(FakeVector);
        _innerMock.Verify(p => p.GenerateEmbeddingAsync("text", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_CacheHit_DoesNotCallInnerProvider()
    {
        // Prime the cache with the first call.
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("cached text", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeVector);

        await _sut.GenerateEmbeddingAsync("cached text", CancellationToken.None);

        // Second call should be served from cache — inner provider must NOT be called again.
        var result = await _sut.GenerateEmbeddingAsync("cached text", CancellationToken.None);

        result.Should().BeEquivalentTo(FakeVector);
        _innerMock.Verify(p => p.GenerateEmbeddingAsync("cached text", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_DifferentTexts_CallsInnerProviderForEach()
    {
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("text A", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeVector);

        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("text B", It.IsAny<CancellationToken>()))
            .ReturnsAsync([0.4f, 0.5f, 0.6f]);

        await _sut.GenerateEmbeddingAsync("text A", CancellationToken.None);
        await _sut.GenerateEmbeddingAsync("text B", CancellationToken.None);

        _innerMock.Verify(p => p.GenerateEmbeddingAsync("text A", It.IsAny<CancellationToken>()), Times.Once);
        _innerMock.Verify(p => p.GenerateEmbeddingAsync("text B", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_CacheHit_ReturnsSameReferenceAsStored()
    {
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("text", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeVector);

        var first = await _sut.GenerateEmbeddingAsync("text", CancellationToken.None);
        var second = await _sut.GenerateEmbeddingAsync("text", CancellationToken.None);

        // Both calls should return the same cached array instance.
        second.Should().BeSameAs(first);
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingsAsync — batch partial cache hit
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingsAsync_EmptyList_ReturnsEmptyList()
    {
        var result = await _sut.GenerateEmbeddingsAsync(Array.Empty<string>(), CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_AllCacheMisses_CallsInnerProviderOnce()
    {
        var texts = new[] { "a", "b", "c" };
        var embeddings = new float[][]
        {
            [1f, 0f],
            [0f, 1f],
            [1f, 1f]
        };

        _innerMock
            .Setup(p => p.GenerateEmbeddingsAsync(texts, It.IsAny<CancellationToken>()))
            .ReturnsAsync(embeddings)
            .Verifiable();

        var results = await _sut.GenerateEmbeddingsAsync(texts, CancellationToken.None);

        results.Should().HaveCount(3);
        _innerMock.Verify(p => p.GenerateEmbeddingsAsync(texts, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_PartialCacheHit_OnlyFetchesMisses()
    {
        // Pre-warm cache for "a" via a single call.
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("a", It.IsAny<CancellationToken>()))
            .ReturnsAsync([1f, 0f]);

        await _sut.GenerateEmbeddingAsync("a", CancellationToken.None);

        // Now batch-fetch "a" (cached) + "b" (not cached).
        var missingTexts = new List<string> { "b" };
        _innerMock
            .Setup(p => p.GenerateEmbeddingsAsync(
                It.Is<IReadOnlyList<string>>(l => l.Count == 1 && l[0] == "b"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([[0f, 1f]]);

        var results = await _sut.GenerateEmbeddingsAsync(new[] { "a", "b" }, CancellationToken.None);

        results.Should().HaveCount(2);
        results[0].Should().BeEquivalentTo(new float[] { 1f, 0f }); // from cache
        results[1].Should().BeEquivalentTo(new float[] { 0f, 1f }); // from inner
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_AllCacheHits_DoesNotCallInnerProvider()
    {
        // Pre-warm cache for "x" and "y".
        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("x", It.IsAny<CancellationToken>()))
            .ReturnsAsync([1f]);

        _innerMock
            .Setup(p => p.GenerateEmbeddingAsync("y", It.IsAny<CancellationToken>()))
            .ReturnsAsync([2f]);

        await _sut.GenerateEmbeddingAsync("x", CancellationToken.None);
        await _sut.GenerateEmbeddingAsync("y", CancellationToken.None);

        // Batch call — both should be in cache; inner batch method must never be called.
        var results = await _sut.GenerateEmbeddingsAsync(new[] { "x", "y" }, CancellationToken.None);

        results.Should().HaveCount(2);
        _innerMock.Verify(
            p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_NullTexts_ThrowsArgumentNullException()
    {
        await FluentActions
            .Awaiting(() => _sut.GenerateEmbeddingsAsync(null!, CancellationToken.None))
            .Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_OrderIsPreserved()
    {
        var texts = new[] { "first", "second", "third" };
        var embeddings = new float[][]
        {
            [1f],
            [2f],
            [3f]
        };

        _innerMock
            .Setup(p => p.GenerateEmbeddingsAsync(texts, It.IsAny<CancellationToken>()))
            .ReturnsAsync(embeddings);

        var results = await _sut.GenerateEmbeddingsAsync(texts, CancellationToken.None);

        results[0][0].Should().Be(1f);
        results[1][0].Should().Be(2f);
        results[2][0].Should().Be(3f);
    }

    // -------------------------------------------------------------------------
    // Constructor — null guards
    // -------------------------------------------------------------------------

    [Fact]
    public void Constructor_NullInner_ThrowsArgumentNullException()
    {
        var cacheOptions = Options.Create(new CacheOptions());
        var act = () => new CachedEmbeddingProvider(null!, _memoryCache, cacheOptions);

        act.Should().Throw<ArgumentNullException>().WithParameterName("inner");
    }

    [Fact]
    public void Constructor_NullCache_ThrowsArgumentNullException()
    {
        var cacheOptions = Options.Create(new CacheOptions());
        var act = () => new CachedEmbeddingProvider(_innerMock.Object, null!, cacheOptions);

        act.Should().Throw<ArgumentNullException>().WithParameterName("cache");
    }

    [Fact]
    public void Constructor_NullCacheOptions_ThrowsArgumentNullException()
    {
        var act = () => new CachedEmbeddingProvider(_innerMock.Object, _memoryCache, null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
