using FluentAssertions;
using Microsoft.Extensions.Options;
using Vectra.Infrastructure.Embeddings;

namespace Vectra.Tests.Unit.Infrastructure;

public sealed class LocalEmbeddingProviderTests
{
    // -------------------------------------------------------------------------
    // Test fixture helpers
    // -------------------------------------------------------------------------

    private static LocalEmbeddingProvider CreateProvider(int dimensions = 128)
    {
        var options = Options.Create(new EmbeddingProviderOptions { Dimensions = dimensions });
        return new LocalEmbeddingProvider(options);
    }

    // -------------------------------------------------------------------------
    // Dimensions property
    // -------------------------------------------------------------------------

    [Fact]
    public void Dimensions_ReturnsConfiguredValue()
    {
        var provider = CreateProvider(dimensions: 256);

        provider.Dimensions.Should().Be(256);
    }

    [Theory]
    [InlineData(64)]
    [InlineData(128)]
    [InlineData(512)]
    [InlineData(1536)]
    public void Dimensions_VariousConfigurations_ReturnsExpectedValue(int dim)
    {
        var provider = CreateProvider(dimensions: dim);

        provider.Dimensions.Should().Be(dim);
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — correct dimensions
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_ReturnsVectorWithCorrectDimension()
    {
        var provider = CreateProvider(dimensions: 64);

        var embedding = await provider.GenerateEmbeddingAsync("test text", CancellationToken.None);

        embedding.Should().HaveCount(64);
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — determinism
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_SameInput_ReturnsSameVector()
    {
        var provider = CreateProvider(dimensions: 128);
        const string text = "hello world";

        var embedding1 = await provider.GenerateEmbeddingAsync(text, CancellationToken.None);
        var embedding2 = await provider.GenerateEmbeddingAsync(text, CancellationToken.None);

        embedding1.Should().BeEquivalentTo(embedding2,
            because: "identical inputs must produce identical embeddings");
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_DifferentInputs_ReturnDifferentVectors()
    {
        var provider = CreateProvider(dimensions: 128);

        var embedding1 = await provider.GenerateEmbeddingAsync("hello world", CancellationToken.None);
        var embedding2 = await provider.GenerateEmbeddingAsync("different text entirely", CancellationToken.None);

        // It is astronomically unlikely for two SHA-256-seeded vectors to be identical.
        embedding1.Should().NotBeEquivalentTo(embedding2);
    }

    [Fact]
    public async Task GenerateEmbeddingAsync_TwoDistinctProviderInstances_SameInputReturnsSameVector()
    {
        // Determinism must be purely content-based, not instance-based.
        var p1 = CreateProvider(dimensions: 64);
        var p2 = CreateProvider(dimensions: 64);
        const string text = "determinism check";

        var e1 = await p1.GenerateEmbeddingAsync(text, CancellationToken.None);
        var e2 = await p2.GenerateEmbeddingAsync(text, CancellationToken.None);

        e1.Should().BeEquivalentTo(e2);
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — unit length
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_ReturnsUnitLengthVector()
    {
        var provider = CreateProvider(dimensions: 128);

        var embedding = await provider.GenerateEmbeddingAsync("unit vector check", CancellationToken.None);

        var magnitude = Math.Sqrt(embedding.Sum(v => (double)v * v));
        magnitude.Should().BeApproximately(1.0, precision: 1e-5,
            because: "the provider normalizes vectors to unit length");
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — cancellation
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var provider = CreateProvider(dimensions: 128);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await provider.GenerateEmbeddingAsync("text", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingAsync — null / whitespace guard
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingAsync_NullOrWhitespace_ThrowsArgumentException()
    {
        var provider = CreateProvider();

        await FluentActions
            .Awaiting(() => provider.GenerateEmbeddingAsync("   ", CancellationToken.None))
            .Should().ThrowAsync<ArgumentException>();
    }

    // -------------------------------------------------------------------------
    // GenerateEmbeddingsAsync — batch
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GenerateEmbeddingsAsync_ReturnsSameCountAsInput()
    {
        var provider = CreateProvider(dimensions: 64);
        var texts = new[] { "first", "second", "third" };

        var results = await provider.GenerateEmbeddingsAsync(texts, CancellationToken.None);

        results.Should().HaveCount(3);
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_EachVectorHasCorrectDimension()
    {
        var provider = CreateProvider(dimensions: 32);
        var texts = new[] { "alpha", "beta", "gamma" };

        var results = await provider.GenerateEmbeddingsAsync(texts, CancellationToken.None);

        results.Should().AllSatisfy(v => v.Should().HaveCount(32));
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_OrderPreserved_MatchesSingleCalls()
    {
        // The i-th batch embedding must equal the single-call embedding for texts[i].
        var provider = CreateProvider(dimensions: 64);
        var texts = new[] { "alpha", "beta", "gamma" };

        var batchResults = await provider.GenerateEmbeddingsAsync(texts, CancellationToken.None);

        for (var i = 0; i < texts.Length; i++)
        {
            var single = await provider.GenerateEmbeddingAsync(texts[i], CancellationToken.None);
            batchResults[i].Should().BeEquivalentTo(single,
                because: $"batch[{i}] must match the single embedding for '{texts[i]}'");
        }
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_EmptyList_ReturnsEmptyList()
    {
        var provider = CreateProvider(dimensions: 64);

        var results = await provider.GenerateEmbeddingsAsync(Array.Empty<string>(), CancellationToken.None);

        results.Should().BeEmpty();
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_NullTexts_ThrowsArgumentNullException()
    {
        var provider = CreateProvider();

        await FluentActions
            .Awaiting(() => provider.GenerateEmbeddingsAsync(null!, CancellationToken.None))
            .Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task GenerateEmbeddingsAsync_CancelledToken_ThrowsOperationCanceledException()
    {
        var provider = CreateProvider(dimensions: 64);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = async () => await provider.GenerateEmbeddingsAsync(new[] { "text" }, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    // -------------------------------------------------------------------------
    // Constructor — null guard
    // -------------------------------------------------------------------------

    [Fact]
    public void Constructor_NullOptions_ThrowsArgumentNullException()
    {
        var act = () => new LocalEmbeddingProvider(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
