using FluentAssertions;
using Moq;
using Vectra.Application.Queries;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Domain.Enums;

namespace Vectra.Tests.Unit.Application;

public sealed class SemanticSearchQueryTests
{
    private readonly Mock<IVectorSearchRepository> _searchRepositoryMock;
    private readonly Mock<IEmbeddingProvider> _embeddingProviderMock;
    private readonly SemanticSearchQuery.Handler _sut;

    private static readonly float[] FakeQueryVector = Enumerable.Range(0, 4).Select(i => (float)i * 0.1f).ToArray();

    public SemanticSearchQueryTests()
    {
        _searchRepositoryMock = new Mock<IVectorSearchRepository>(MockBehavior.Strict);
        _embeddingProviderMock = new Mock<IEmbeddingProvider>(MockBehavior.Strict);

        _sut = new SemanticSearchQuery.Handler(
            _searchRepositoryMock.Object,
            _embeddingProviderMock.Object);
    }

    // -------------------------------------------------------------------------
    // Happy path
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_ValidQuery_ReturnsSearchResults()
    {
        // Arrange
        var query = new SemanticSearchQuery("machine learning", TopK: 5, DistanceMetric.Cosine);
        var document = CreateDocument("doc1", "Machine learning basics");
        var repoResults = new List<(Document, double)> { (document, 0.95) };

        SetupMocks(query.Query, FakeQueryVector, repoResults, query.TopK, query.DistanceMetric);

        // Act
        var results = await _sut.Handle(query, CancellationToken.None);

        // Assert
        results.Should().HaveCount(1);
        results[0].DocumentId.Should().Be(document.Id);
        results[0].Title.Should().Be("doc1");
        results[0].Score.Should().Be(0.95);
    }

    [Fact]
    public async Task Handle_ValidQuery_ResultsHaveCorrectOneBasedRanks()
    {
        // Arrange
        var query = new SemanticSearchQuery("neural networks", TopK: 3);
        var documents = Enumerable.Range(1, 3)
            .Select(i => CreateDocument($"Title {i}", $"Content {i}"))
            .ToList();

        var repoResults = documents.Select((d, i) => (d, 1.0 - i * 0.1)).ToList();

        SetupMocks(query.Query, FakeQueryVector, repoResults, query.TopK, query.DistanceMetric);

        // Act
        var results = await _sut.Handle(query, CancellationToken.None);

        // Assert — ranks must be 1, 2, 3 (one-based)
        results.Select(r => r.Rank).Should().BeEquivalentTo(new[] { 1, 2, 3 }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Handle_NoResults_ReturnsEmptyList()
    {
        // Arrange
        var query = new SemanticSearchQuery("obscure topic", TopK: 10);

        SetupMocks(query.Query, FakeQueryVector, [], query.TopK, query.DistanceMetric);

        // Act
        var results = await _sut.Handle(query, CancellationToken.None);

        // Assert
        results.Should().BeEmpty();
    }

    // -------------------------------------------------------------------------
    // Embedding provider interaction
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_ValidQuery_GeneratesEmbeddingWithCorrectText()
    {
        // Arrange
        var query = new SemanticSearchQuery("exact search text", TopK: 5);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync("exact search text", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeQueryVector)
            .Verifiable();

        _searchRepositoryMock
            .Setup(r => r.SearchByVectorAsync(FakeQueryVector, query.TopK, query.DistanceMetric, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Document, double)>());

        // Act
        await _sut.Handle(query, CancellationToken.None);

        // Assert
        _embeddingProviderMock.Verify(
            p => p.GenerateEmbeddingAsync("exact search text", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // -------------------------------------------------------------------------
    // Search repository interaction
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_ValidQuery_CallsSearchRepositoryWithEmbedding()
    {
        // Arrange
        var query = new SemanticSearchQuery("query text", TopK: 7, DistanceMetric.L2);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(query.Query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeQueryVector);

        _searchRepositoryMock
            .Setup(r => r.SearchByVectorAsync(FakeQueryVector, 7, DistanceMetric.L2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Document, double)>())
            .Verifiable();

        // Act
        await _sut.Handle(query, CancellationToken.None);

        // Assert
        _searchRepositoryMock.Verify(
            r => r.SearchByVectorAsync(FakeQueryVector, 7, DistanceMetric.L2, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [InlineData(DistanceMetric.Cosine)]
    [InlineData(DistanceMetric.L2)]
    [InlineData(DistanceMetric.InnerProduct)]
    public async Task Handle_DifferentMetrics_ForwardsMetricToRepository(DistanceMetric metric)
    {
        // Arrange
        var query = new SemanticSearchQuery("query", TopK: 5, metric);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(query.Query, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeQueryVector);

        _searchRepositoryMock
            .Setup(r => r.SearchByVectorAsync(FakeQueryVector, 5, metric, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<(Document, double)>())
            .Verifiable();

        // Act
        await _sut.Handle(query, CancellationToken.None);

        // Assert
        _searchRepositoryMock.Verify(
            r => r.SearchByVectorAsync(FakeQueryVector, 5, metric, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // -------------------------------------------------------------------------
    // DTO mapping
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_Results_MappedToSearchResultDtoCorrectly()
    {
        // Arrange
        var query = new SemanticSearchQuery("test", TopK: 1);
        var doc = CreateDocument("Mapped Title", "Mapped Content");
        var repoResults = new List<(Document, double)> { (doc, 0.77) };

        SetupMocks(query.Query, FakeQueryVector, repoResults, query.TopK, query.DistanceMetric);

        // Act
        var results = await _sut.Handle(query, CancellationToken.None);

        // Assert
        var dto = results[0];
        dto.DocumentId.Should().Be(doc.Id);
        dto.Title.Should().Be("Mapped Title");
        dto.Content.Should().Be("Mapped Content");
        dto.Score.Should().Be(0.77);
        dto.Rank.Should().Be(1);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private void SetupMocks(
        string queryText,
        float[] queryVector,
        IReadOnlyList<(Document, double)> results,
        int topK,
        DistanceMetric metric)
    {
        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(queryText, It.IsAny<CancellationToken>()))
            .ReturnsAsync(queryVector);

        _searchRepositoryMock
            .Setup(r => r.SearchByVectorAsync(queryVector, topK, metric, It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
    }

    private static Document CreateDocument(string title, string content) =>
        new()
        {
            Id = Guid.NewGuid(),
            Title = title,
            Content = content,
            CreatedAtUtc = DateTime.UtcNow
        };
}
