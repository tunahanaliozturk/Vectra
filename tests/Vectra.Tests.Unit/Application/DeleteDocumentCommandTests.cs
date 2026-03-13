using FluentAssertions;
using Moq;
using Vectra.Application.Commands;
using Vectra.Domain.Abstractions;

namespace Vectra.Tests.Unit.Application;

public sealed class DeleteDocumentCommandTests
{
    private readonly Mock<IDocumentRepository> _documentRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly DeleteDocumentCommand.Handler _sut;

    public DeleteDocumentCommandTests()
    {
        _documentRepositoryMock = new Mock<IDocumentRepository>(MockBehavior.Strict);
        _unitOfWorkMock = new Mock<IUnitOfWork>(MockBehavior.Strict);

        _sut = new DeleteDocumentCommand.Handler(
            _documentRepositoryMock.Object,
            _unitOfWorkMock.Object);
    }

    // -------------------------------------------------------------------------
    // Document exists — successful delete
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_DocumentExists_ReturnsTrue()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _documentRepositoryMock
            .Setup(r => r.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_DocumentExists_CallsDeleteExactlyOnce()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _documentRepositoryMock
            .Setup(r => r.DeleteAsync(id, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        _documentRepositoryMock.Verify(
            r => r.DeleteAsync(id, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_DocumentExists_SavesChangesExactlyOnce()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _documentRepositoryMock
            .Setup(r => r.DeleteAsync(id, It.IsAny<CancellationToken>()))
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

    // -------------------------------------------------------------------------
    // Document does not exist — short-circuit without mutation
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_DocumentDoesNotExist_ReturnsFalse()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _sut.Handle(command, CancellationToken.None);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_DocumentDoesNotExist_NeverCallsDelete()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert — DeleteAsync must never be called when the document doesn't exist.
        _documentRepositoryMock.Verify(
            r => r.DeleteAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Handle_DocumentDoesNotExist_NeverSavesChanges()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new DeleteDocumentCommand(id);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert — SaveChangesAsync must never be called when the document doesn't exist.
        _unitOfWorkMock.Verify(
            u => u.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // -------------------------------------------------------------------------
    // Correct identifier is forwarded
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Handle_DocumentExists_ChecksExistenceWithCorrectId()
    {
        // Arrange
        var expectedId = Guid.NewGuid();
        var command = new DeleteDocumentCommand(expectedId);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(expectedId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true)
            .Verifiable();

        _documentRepositoryMock
            .Setup(r => r.DeleteAsync(expectedId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        _documentRepositoryMock.Verify(r => r.ExistsAsync(expectedId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DocumentExists_DeletesWithCorrectId()
    {
        // Arrange
        var expectedId = Guid.NewGuid();
        var command = new DeleteDocumentCommand(expectedId);

        _documentRepositoryMock
            .Setup(r => r.ExistsAsync(expectedId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _documentRepositoryMock
            .Setup(r => r.DeleteAsync(expectedId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Verifiable();

        _unitOfWorkMock
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        // Act
        await _sut.Handle(command, CancellationToken.None);

        // Assert
        _documentRepositoryMock.Verify(r => r.DeleteAsync(expectedId, It.IsAny<CancellationToken>()), Times.Once);
    }
}
