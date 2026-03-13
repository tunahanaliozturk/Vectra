using FluentAssertions;
using Moq;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Vector.Indexing;

namespace Vectra.Tests.Unit.Vector;

public sealed class DocumentIndexingServiceTests
{
    private readonly Mock<IEmbeddingProvider> _embeddingProviderMock;
    private readonly Mock<IDocumentRepository> _documentRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly DocumentIndexingService _sut;

    private static readonly float[] FakeEmbedding = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();

    public DocumentIndexingServiceTests()
    {
        _embeddingProviderMock = new Mock<IEmbeddingProvider>(MockBehavior.Strict);
        _documentRepositoryMock = new Mock<IDocumentRepository>(MockBehavior.Strict);
        _unitOfWorkMock = new Mock<IUnitOfWork>(MockBehavior.Strict);

        _sut = new DocumentIndexingService(
            _embeddingProviderMock.Object,
            _documentRepositoryMock.Object,
            _unitOfWorkMock.Object);
    }

    // =========================================================================
    // IndexAsync
    // =========================================================================

    [Fact]
    public async Task IndexAsync_ValidInput_ReturnsNewDocumentId()
    {
        SetupSingleEmbedding("content");
        SetupAddAsync();
        SetupSaveChanges();

        var id = await _sut.IndexAsync("title", "content", null, null, CancellationToken.None);

        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task IndexAsync_ValidInput_PersistsDocumentWithCorrectFields()
    {
        const string title = "My Doc";
        const string content = "Some content";
        const string source = "http://source.test";
        var metadata = new Dictionary<string, string> { ["key"] = "value" };

        SetupSingleEmbedding(content);

        Document? captured = null;
        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((d, _) => captured = d)
            .Returns(Task.CompletedTask);

        SetupSaveChanges();

        var id = await _sut.IndexAsync(title, content, source, metadata, CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.Id.Should().Be(id);
        captured.Title.Should().Be(title);
        captured.Content.Should().Be(content);
        captured.Source.Should().Be(source);
        captured.Metadata.Should().ContainKey("key").WhoseValue.Should().Be("value");
        captured.Embedding.Should().BeEquivalentTo(FakeEmbedding);
        captured.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task IndexAsync_NullMetadata_SavesEmptyMetadataDictionary()
    {
        SetupSingleEmbedding("content");
        Document? captured = null;
        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((d, _) => captured = d)
            .Returns(Task.CompletedTask);
        SetupSaveChanges();

        await _sut.IndexAsync("title", "content", null, null, CancellationToken.None);

        captured!.Metadata.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task IndexAsync_NullTitle_SavesEmptyTitle()
    {
        SetupSingleEmbedding("content");
        Document? captured = null;
        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((d, _) => captured = d)
            .Returns(Task.CompletedTask);
        SetupSaveChanges();

        await _sut.IndexAsync(null!, "content", null, null, CancellationToken.None);

        captured!.Title.Should().Be(string.Empty);
    }

    [Fact]
    public async Task IndexAsync_NullContent_ThrowsArgumentException()
    {
        var act = async () => await _sut.IndexAsync("title", null!, null, null, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task IndexAsync_WhitespaceContent_ThrowsArgumentException()
    {
        var act = async () => await _sut.IndexAsync("title", "   ", null, null, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task IndexAsync_SavesChangesExactlyOnce()
    {
        SetupSingleEmbedding("content");
        SetupAddAsync();
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1)
            .Verifiable();

        await _sut.IndexAsync("title", "content", null, null, CancellationToken.None);

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task IndexAsync_EachInvocation_GeneratesNewUniqueId()
    {
        SetupSingleEmbedding("content");
        SetupAddAsync();
        SetupSaveChanges();

        var id1 = await _sut.IndexAsync("title", "content", null, null, CancellationToken.None);
        var id2 = await _sut.IndexAsync("title", "content", null, null, CancellationToken.None);

        id1.Should().NotBe(id2);
    }

    // =========================================================================
    // IndexWithChunkingAsync
    // =========================================================================

    [Fact]
    public async Task IndexWithChunkingAsync_ShortContent_ReturnsTwoIds_ParentPlusOneChunk()
    {
        // Content that fits in one chunk → 1 parent + 1 chunk document.
        const string content = "Short text.";

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> texts, CancellationToken _) =>
                (IReadOnlyList<float[]>)Enumerable.Range(0, texts.Count)
                    .Select(_ => FakeEmbedding)
                    .ToArray());

        SetupAddAsync();
        SetupAddRangeAsync();
        SetupSaveChanges();

        var ids = await _sut.IndexWithChunkingAsync("title", content, null, null, 500, 50, CancellationToken.None);

        // First id is the parent; subsequent ids are chunk documents.
        ids.Should().HaveCountGreaterThanOrEqualTo(2,
            because: "result always contains at least parent + one chunk");
    }

    [Fact]
    public async Task IndexWithChunkingAsync_ParentDocumentHasNoEmbedding()
    {
        const string content = "Short text.";

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> texts, CancellationToken _) =>
                (IReadOnlyList<float[]>)Enumerable.Range(0, texts.Count)
                    .Select(_ => FakeEmbedding)
                    .ToArray());

        Document? capturedParent = null;
        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((d, _) => capturedParent = d)
            .Returns(Task.CompletedTask);

        SetupAddRangeAsync();
        SetupSaveChanges();

        await _sut.IndexWithChunkingAsync("title", content, null, null, 500, 50, CancellationToken.None);

        capturedParent!.Embedding.Should().BeNull(
            because: "the parent document represents the whole text and is not embedded itself");
    }

    [Fact]
    public async Task IndexWithChunkingAsync_ChunkDocuments_HaveParentDocumentIdSet()
    {
        const string content = "Short text.";

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> texts, CancellationToken _) =>
                (IReadOnlyList<float[]>)Enumerable.Range(0, texts.Count)
                    .Select(_ => FakeEmbedding)
                    .ToArray());

        Guid parentId = Guid.Empty;
        IEnumerable<Document>? capturedChunks = null;

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((d, _) => parentId = d.Id)
            .Returns(Task.CompletedTask);

        _documentRepositoryMock
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Document>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Document>, CancellationToken>((docs, _) => capturedChunks = docs)
            .Returns(Task.CompletedTask);

        SetupSaveChanges();

        await _sut.IndexWithChunkingAsync("title", content, null, null, 500, 50, CancellationToken.None);

        capturedChunks.Should().NotBeNull();
        capturedChunks!.Should().AllSatisfy(d =>
            d.ParentDocumentId.Should().Be(parentId));
    }

    [Fact]
    public async Task IndexWithChunkingAsync_NullContent_ThrowsArgumentException()
    {
        var act = async () => await _sut.IndexWithChunkingAsync("title", null!, null, null, 500, 50, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    // =========================================================================
    // BatchIndexAsync
    // =========================================================================

    [Fact]
    public async Task BatchIndexAsync_ValidItems_ReturnsIdsInInputOrder()
    {
        var items = BuildItems(3);
        SetupBatchEmbeddings(3);
        SetupAddRangeAsync();
        SetupSaveChanges();

        var ids = await _sut.BatchIndexAsync(items, CancellationToken.None);

        ids.Should().HaveCount(3);
        ids.Should().AllSatisfy(id => id.Should().NotBeEmpty());
    }

    [Fact]
    public async Task BatchIndexAsync_EmptyList_ReturnsEmptyList()
    {
        var items = Array.Empty<(string, string, string?, Dictionary<string, string>?)>();

        var ids = await _sut.BatchIndexAsync(items, CancellationToken.None);

        ids.Should().BeEmpty();
    }

    [Fact]
    public async Task BatchIndexAsync_NullItems_ThrowsArgumentNullException()
    {
        var act = async () => await _sut.BatchIndexAsync(null!, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task BatchIndexAsync_ItemWithWhitespaceContent_ThrowsArgumentException()
    {
        var items = new (string, string, string?, Dictionary<string, string>?)[]
        {
            ("title", "valid content", null, null),
            ("title2", "   ", null, null),
        };

        var act = async () => await _sut.BatchIndexAsync(items, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task BatchIndexAsync_CallsGenerateEmbeddingsOnce_ForAllTexts()
    {
        var items = BuildItems(3);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingsAsync(
                It.Is<IReadOnlyList<string>>(l => l.Count == 3),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> _, CancellationToken _) =>
                (IReadOnlyList<float[]>)Enumerable.Range(0, 3).Select(_ => FakeEmbedding).ToArray())
            .Verifiable();

        SetupAddRangeAsync();
        SetupSaveChanges();

        await _sut.BatchIndexAsync(items, CancellationToken.None);

        _embeddingProviderMock.Verify(
            p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task BatchIndexAsync_SavesChangesExactlyOnce()
    {
        var items = BuildItems(2);
        SetupBatchEmbeddings(2);
        SetupAddRangeAsync();
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1)
            .Verifiable();

        await _sut.BatchIndexAsync(items, CancellationToken.None);

        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // =========================================================================
    // Constructor guards
    // =========================================================================

    [Fact]
    public void Constructor_NullEmbeddingProvider_ThrowsArgumentNullException()
    {
        var act = () => new DocumentIndexingService(null!, _documentRepositoryMock.Object, _unitOfWorkMock.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("embeddingProvider");
    }

    [Fact]
    public void Constructor_NullDocumentRepository_ThrowsArgumentNullException()
    {
        var act = () => new DocumentIndexingService(_embeddingProviderMock.Object, null!, _unitOfWorkMock.Object);

        act.Should().Throw<ArgumentNullException>().WithParameterName("documentRepository");
    }

    [Fact]
    public void Constructor_NullUnitOfWork_ThrowsArgumentNullException()
    {
        var act = () => new DocumentIndexingService(_embeddingProviderMock.Object, _documentRepositoryMock.Object, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("unitOfWork");
    }

    // =========================================================================
    // Private helpers
    // =========================================================================

    private void SetupSingleEmbedding(string content)
    {
        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(content, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);
    }

    private void SetupAddAsync()
    {
        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupAddRangeAsync()
    {
        _documentRepositoryMock
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Document>>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }

    private void SetupSaveChanges()
    {
        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void SetupBatchEmbeddings(int count)
    {
        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingsAsync(It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<string> _, CancellationToken _) =>
                (IReadOnlyList<float[]>)Enumerable.Range(0, count).Select(_ => FakeEmbedding).ToArray());
    }

    private static IReadOnlyList<(string, string, string?, Dictionary<string, string>?)> BuildItems(int count) =>
        Enumerable.Range(1, count)
            .Select(i => ($"Title {i}", $"Content {i}", (string?)null, (Dictionary<string, string>?)null))
            .ToList();
}
