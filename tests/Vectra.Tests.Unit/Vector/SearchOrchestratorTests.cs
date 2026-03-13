using FluentAssertions;
using Moq;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Domain.Enums;
using Vectra.Vector.Search;

namespace Vectra.Tests.Unit.Vector;

public sealed class SearchOrchestratorTests
{
    private readonly Mock<IEmbeddingProvider> _embeddingProviderMock;
    private readonly Mock<IVectorSearchRepository> _vectorSearchRepositoryMock;
    private readonly SearchOrchestrator _sut;

    private static readonly float[] FakeVector = Enumerable.Range(0, 4).Select(i => (float)i * 0.25f).ToArray();

    public SearchOrchestratorTests()
    {
        _embeddingProviderMock = new Mock<IEmbeddingProvider>(MockBehavior.Strict);
        _vectorSearchRepositoryMock = new Mock<IVectorSearchRepository>(MockBehavior.Strict);

        _sut = new SearchOrchestrator(
            _embeddingProviderMock.Object,
            _vectorSearchRepositoryMock.Object);
    }

    // =========================================================================
    // SemanticSearchAsync — happy paths
    // =========================================================================

    [Fact]
    public async Task SemanticSearchAsync_ValidQuery_ReturnsResults()
    {
        var docs = BuildDocuments(3);
        SetupEmbedding("query", FakeVector);
        SetupVectorSearch(FakeVector, 3, DistanceMetric.Cosine, BuildRepoResults(docs));

        var results = await _sut.SemanticSearchAsync("query", topK: 3, DistanceMetric.Cosine, CancellationToken.None);

        results.Should().HaveCount(3);
    }

    [Fact]
    public async Task SemanticSearchAsync_ResultsHaveOneBasedRanks()
    {
        var docs = BuildDocuments(3);
        SetupEmbedding("query", FakeVector);
        SetupVectorSearch(FakeVector, 3, DistanceMetric.Cosine, BuildRepoResults(docs));

        var results = await _sut.SemanticSearchAsync("query", topK: 3, DistanceMetric.Cosine, CancellationToken.None);

        results.Select(r => r.Rank).Should().BeEquivalentTo(new[] { 1, 2, 3 },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task SemanticSearchAsync_MapsDocumentFieldsCorrectly()
    {
        var doc = new Document
        {
            Id = Guid.NewGuid(),
            Title = "Expected Title",
            Content = "Expected Content",
            Source = "http://expected.source",
            Metadata = new Dictionary<string, string> { ["tag"] = "test" },
            CreatedAtUtc = DateTime.UtcNow
        };

        SetupEmbedding("query", FakeVector);
        SetupVectorSearch(FakeVector, 1, DistanceMetric.Cosine, [(doc, 0.88)]);

        var results = await _sut.SemanticSearchAsync("query", topK: 1, DistanceMetric.Cosine, CancellationToken.None);

        var result = results[0];
        result.DocumentId.Should().Be(doc.Id);
        result.Title.Should().Be("Expected Title");
        result.Content.Should().Be("Expected Content");
        result.Source.Should().Be("http://expected.source");
        result.Score.Should().Be(0.88);
        result.Rank.Should().Be(1);
        result.Metadata.Should().ContainKey("tag").WhoseValue.Should().Be("test");
    }

    [Fact]
    public async Task SemanticSearchAsync_NoResults_ReturnsEmptyArray()
    {
        SetupEmbedding("query", FakeVector);
        SetupVectorSearch(FakeVector, 5, DistanceMetric.Cosine, []);

        var results = await _sut.SemanticSearchAsync("query", topK: 5, DistanceMetric.Cosine, CancellationToken.None);

        results.Should().BeEmpty();
    }

    [Fact]
    public async Task SemanticSearchAsync_GeneratesEmbeddingWithExactQueryText()
    {
        SetupEmbedding("precise query text", FakeVector);
        SetupVectorSearch(FakeVector, 5, DistanceMetric.Cosine, []);

        await _sut.SemanticSearchAsync("precise query text", topK: 5, DistanceMetric.Cosine, CancellationToken.None);

        _embeddingProviderMock.Verify(
            p => p.GenerateEmbeddingAsync("precise query text", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.L2)]
    [InlineData(DistanceMetric.InnerProduct)]
    public async Task SemanticSearchAsync_ForwardsMetricToRepository(DistanceMetric metric)
    {
        SetupEmbedding("query", FakeVector);
        SetupVectorSearch(FakeVector, 5, metric, []);

        await _sut.SemanticSearchAsync("query", topK: 5, metric, CancellationToken.None);

        _vectorSearchRepositoryMock.Verify(
            r => r.SearchByVectorAsync(FakeVector, 5, metric, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // =========================================================================
    // SemanticSearchAsync — validation
    // =========================================================================

    [Fact]
    public async Task SemanticSearchAsync_NullOrEmptyQuery_ThrowsArgumentException()
    {
        var act = async () =>
            await _sut.SemanticSearchAsync("", topK: 5, DistanceMetric.Cosine, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SemanticSearchAsync_WhitespaceQuery_ThrowsArgumentException()
    {
        var act = async () =>
            await _sut.SemanticSearchAsync("   ", topK: 5, DistanceMetric.Cosine, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public async Task SemanticSearchAsync_ZeroOrNegativeTopK_ThrowsArgumentOutOfRangeException(int topK)
    {
        var act = async () =>
            await _sut.SemanticSearchAsync("query", topK, DistanceMetric.Cosine, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("topK");
    }

    // =========================================================================
    // HybridSearchAsync — happy paths
    // =========================================================================

    [Fact]
    public async Task HybridSearchAsync_ValidArguments_ReturnsResults()
    {
        var docs = BuildDocuments(2);
        SetupEmbedding("semantic query", FakeVector);
        SetupHybridSearch(FakeVector, "keyword", 2, 0.7, BuildRepoResults(docs));

        var results = await _sut.HybridSearchAsync(
            "semantic query", "keyword", topK: 2, semanticWeight: 0.7, CancellationToken.None);

        results.Should().HaveCount(2);
    }

    [Fact]
    public async Task HybridSearchAsync_ForwardsKeywordAndWeightToRepository()
    {
        SetupEmbedding("query", FakeVector);
        _vectorSearchRepositoryMock
            .Setup(r => r.HybridSearchAsync(FakeVector, "the keyword", 5, 0.6, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Document, double)>())
            .Verifiable();

        await _sut.HybridSearchAsync("query", "the keyword", topK: 5, semanticWeight: 0.6, CancellationToken.None);

        _vectorSearchRepositoryMock.Verify(
            r => r.HybridSearchAsync(FakeVector, "the keyword", 5, 0.6, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    public async Task HybridSearchAsync_ValidSemanticWeights_DoNotThrow(double weight)
    {
        SetupEmbedding("query", FakeVector);
        SetupHybridSearch(FakeVector, "keyword", 5, weight, []);

        var act = async () =>
            await _sut.HybridSearchAsync("query", "keyword", topK: 5, semanticWeight: weight, CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    // =========================================================================
    // HybridSearchAsync — validation
    // =========================================================================

    [Fact]
    public async Task HybridSearchAsync_EmptyQuery_ThrowsArgumentException()
    {
        var act = async () =>
            await _sut.HybridSearchAsync("", "keyword", topK: 5, semanticWeight: 0.7, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task HybridSearchAsync_EmptyKeyword_ThrowsArgumentException()
    {
        var act = async () =>
            await _sut.HybridSearchAsync("query", "", topK: 5, semanticWeight: 0.7, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task HybridSearchAsync_ZeroOrNegativeTopK_ThrowsArgumentOutOfRangeException(int topK)
    {
        var act = async () =>
            await _sut.HybridSearchAsync("query", "keyword", topK, semanticWeight: 0.7, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("topK");
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(-100.0)]
    [InlineData(200.0)]
    public async Task HybridSearchAsync_SemanticWeightOutOfRange_ThrowsArgumentOutOfRangeException(double weight)
    {
        var act = async () =>
            await _sut.HybridSearchAsync("query", "keyword", topK: 5, semanticWeight: weight, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("semanticWeight");
    }

    // =========================================================================
    // SimilarDocumentsAsync — happy paths
    // =========================================================================

    [Fact]
    public async Task SimilarDocumentsAsync_ValidDocumentId_ReturnsResults()
    {
        var documentId = Guid.NewGuid();
        var docs = BuildDocuments(2);
        SetupFindSimilar(documentId, 2, BuildRepoResults(docs));

        var results = await _sut.SimilarDocumentsAsync(documentId, topK: 2, CancellationToken.None);

        results.Should().HaveCount(2);
    }

    [Fact]
    public async Task SimilarDocumentsAsync_DoesNotCallEmbeddingProvider()
    {
        var documentId = Guid.NewGuid();
        SetupFindSimilar(documentId, 5, []);

        await _sut.SimilarDocumentsAsync(documentId, topK: 5, CancellationToken.None);

        // No embedding call expected — repository already holds the reference vector.
        _embeddingProviderMock.Verify(
            p => p.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task SimilarDocumentsAsync_ZeroOrNegativeTopK_ThrowsArgumentOutOfRangeException(int topK)
    {
        var act = async () =>
            await _sut.SimilarDocumentsAsync(Guid.NewGuid(), topK, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>()
            .WithParameterName("topK");
    }

    // =========================================================================
    // Constructor guards
    // =========================================================================

    [Fact]
    public void Constructor_NullEmbeddingProvider_ThrowsArgumentNullException()
    {
        var act = () => new SearchOrchestrator(null!, _vectorSearchRepositoryMock.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("embeddingProvider");
    }

    [Fact]
    public void Constructor_NullRepository_ThrowsArgumentNullException()
    {
        var act = () => new SearchOrchestrator(_embeddingProviderMock.Object, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("vectorSearchRepository");
    }

    // =========================================================================
    // Private helpers
    // =========================================================================

    private void SetupEmbedding(string text, float[] vector)
    {
        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(text, It.IsAny<CancellationToken>()))
            .ReturnsAsync(vector);
    }

    private void SetupVectorSearch(float[] vector, int topK, DistanceMetric metric,
        IReadOnlyList<(Document, double)> results)
    {
        _vectorSearchRepositoryMock
            .Setup(r => r.SearchByVectorAsync(vector, topK, metric, It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
    }

    private void SetupHybridSearch(float[] vector, string keyword, int topK, double weight,
        IReadOnlyList<(Document, double)> results)
    {
        _vectorSearchRepositoryMock
            .Setup(r => r.HybridSearchAsync(vector, keyword, topK, weight, It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
    }

    private void SetupFindSimilar(Guid documentId, int topK, IReadOnlyList<(Document, double)> results)
    {
        _vectorSearchRepositoryMock
            .Setup(r => r.FindSimilarAsync(documentId, topK, It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
    }

    private static List<Document> BuildDocuments(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new Document
            {
                Id = Guid.NewGuid(),
                Title = $"Title {i}",
                Content = $"Content {i}",
                Metadata = new Dictionary<string, string>(),
                CreatedAtUtc = DateTime.UtcNow
            })
            .ToList();

    private static IReadOnlyList<(Document Document, double Score)> BuildRepoResults(List<Document> docs) =>
        docs.Select((d, i) => (d, 1.0 - i * 0.1)).ToList().AsReadOnly();
}
