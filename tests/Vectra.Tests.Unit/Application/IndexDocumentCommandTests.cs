using FluentAssertions;
using Moq;
using Vectra.Application.Commands;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;

namespace Vectra.Tests.Unit.Application;

public sealed class IndexDocumentCommandTests
{
    private readonly Mock<IDocumentRepository> _documentRepositoryMock;
    private readonly Mock<IEmbeddingProvider> _embeddingProviderMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly IndexDocumentCommand.Handler _sut;

    private static readonly float[] FakeEmbedding = Enumerable.Range(0, 8).Select(i => (float)i).ToArray();

    public IndexDocumentCommandTests()
    {
        _documentRepositoryMock = new Mock<IDocumentRepository>(MockBehavior.Strict);
        _embeddingProviderMock = new Mock<IEmbeddingProvider>(MockBehavior.Strict);
        _unitOfWorkMock = new Mock<IUnitOfWork>(MockBehavior.Strict);

        _sut = new IndexDocumentCommand.Handler(
            _documentRepositoryMock.Object,
            _embeddingProviderMock.Object,
            _unitOfWorkMock.Object);
    }

    // -------------------------------------------------------------------------
    // Happy path
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_ValidCommand_ReturnsNewDocumentId()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Some content", null, null);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(command.Content, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var id = await _sut.Handle(command, CancellationToken.None);

        // Assert
        id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Handle_ValidCommand_PersistsDocumentWithCorrectProperties()
    {
        // Arrange
        var metadata = new Dictionary<string, string> { ["author"] = "test" };
        var command = new IndexDocumentCommand("My Title", "My content.", "http://source.test", metadata);

        Document? capturedDocument = null;

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(command.Content, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((doc, _) => capturedDocument = doc)
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var id = await _sut.Handle(command, CancellationToken.None);

        // Assert
        capturedDocument.Should().NotBeNull();
        capturedDocument!.Id.Should().Be(id);
        capturedDocument.Title.Should().Be("My Title");
        capturedDocument.Content.Should().Be("My content.");
        capturedDocument.Source.Should().Be("http://source.test");
        capturedDocument.Metadata.Should().ContainKey("author").WhoseValue.Should().Be("test");
        capturedDocument.Embedding.Should().BeEquivalentTo(FakeEmbedding);
        capturedDocument.CreatedAtUtc.Should().BeCloseTo(DateTime.UtcNow, precision: TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Handle_NullMetadata_PersistsDocumentWithEmptyMetadata()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Content", null, null);
        Document? capturedDocument = null;

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(command.Content, It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((doc, _) => capturedDocument = doc)
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        capturedDocument!.Metadata.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task Handle_ValidCommand_CallsEmbeddingProviderWithCorrectContent()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Exact content to embed", null, null);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync("Exact content to embed", It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding)
            .Verifiable();

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        _embeddingProviderMock.Verify(
            p => p.GenerateEmbeddingAsync("Exact content to embed", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ValidCommand_SavesChangesExactlyOnce()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Content", null, null);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1)
            .Verifiable();

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ValidCommand_ReturnedIdMatchesSavedDocumentId()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Content", null, null);
        Guid capturedId = Guid.Empty;

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Callback<Document, CancellationToken>((doc, _) => capturedId = doc.Id)
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var returnedId = await _sut.Handle(command, CancellationToken.None);

        // Assert
        returnedId.Should().Be(capturedId);
    }

    [Fact]
    public async Task Handle_EachCall_GeneratesUniqueDocumentId()
    {
        // Arrange
        var command = new IndexDocumentCommand("Title", "Content", null, null);

        _embeddingProviderMock
            .Setup(p => p.GenerateEmbeddingAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(FakeEmbedding);

        _documentRepositoryMock
            .Setup(r => r.AddAsync(It.IsAny<Document>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var id1 = await _sut.Handle(command, CancellationToken.None);
        var id2 = await _sut.Handle(command, CancellationToken.None);

        // Assert
        id1.Should().NotBe(id2);
    }
}
