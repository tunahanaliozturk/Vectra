using FluentAssertions;
using Vectra.Domain.ValueObjects;

namespace Vectra.Tests.Unit.Domain;

public sealed class SimilarityScoreTests
{
    private static readonly Guid SampleDocumentId = Guid.NewGuid();

    // -------------------------------------------------------------------------
    // Create — happy paths
    // -------------------------------------------------------------------------

    [Fact]
    public void Create_ValidArguments_ReturnsSimilarityScore()
    {
        var result = SimilarityScore.Create(SampleDocumentId, score: 0.85, rank: 1);

        result.Should().NotBeNull();
        result.DocumentId.Should().Be(SampleDocumentId);
        result.Score.Should().Be(0.85);
        result.Rank.Should().Be(1);
    }

    [Fact]
    public void Create_ScoreOfZero_IsValid()
    {
        var result = SimilarityScore.Create(SampleDocumentId, score: 0.0, rank: 1);

        result.Score.Should().Be(0.0);
    }

    [Fact]
    public void Create_ScoreOfOne_IsValid()
    {
        var result = SimilarityScore.Create(SampleDocumentId, score: 1.0, rank: 1);

        result.Score.Should().Be(1.0);
    }

    [Fact]
    public void Create_RankOfOne_IsValid()
    {
        var result = SimilarityScore.Create(SampleDocumentId, score: 0.5, rank: 1);

        result.Rank.Should().Be(1);
    }

    [Fact]
    public void Create_HighRank_IsValid()
    {
        var result = SimilarityScore.Create(SampleDocumentId, score: 0.1, rank: 100);

        result.Rank.Should().Be(100);
    }

    [Fact]
    public void Create_EmptyDocumentId_IsValid()
    {
        // Guid.Empty is technically a valid Guid value; no constraint prohibits it.
        var result = SimilarityScore.Create(Guid.Empty, score: 0.5, rank: 1);

        result.DocumentId.Should().Be(Guid.Empty);
    }

    // -------------------------------------------------------------------------
    // Create — score out of range
    // -------------------------------------------------------------------------

    [Fact]
    public void Create_ScoreNegative_ThrowsArgumentOutOfRangeException()
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, score: -0.001, rank: 1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("score");
    }

    [Fact]
    public void Create_ScoreGreaterThanOne_ThrowsArgumentOutOfRangeException()
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, score: 1.001, rank: 1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("score");
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(-100.0)]
    [InlineData(1.01)]
    [InlineData(double.MaxValue)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.PositiveInfinity)]
    public void Create_ScoreOutOfRange_ThrowsArgumentOutOfRangeException(double invalidScore)
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, invalidScore, rank: 1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("score");
    }

    // -------------------------------------------------------------------------
    // Create — rank out of range
    // -------------------------------------------------------------------------

    [Fact]
    public void Create_RankZero_ThrowsArgumentOutOfRangeException()
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, score: 0.5, rank: 0);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("rank");
    }

    [Fact]
    public void Create_RankNegative_ThrowsArgumentOutOfRangeException()
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, score: 0.5, rank: -1);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("rank");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    [InlineData(int.MinValue)]
    public void Create_RankLessThanOne_ThrowsArgumentOutOfRangeException(int invalidRank)
    {
        var act = () => SimilarityScore.Create(SampleDocumentId, score: 0.5, invalidRank);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithParameterName("rank");
    }

    // -------------------------------------------------------------------------
    // Record equality (value semantics)
    // -------------------------------------------------------------------------

    [Fact]
    public void SimilarityScore_SameValues_AreEqual()
    {
        var id = Guid.NewGuid();
        var s1 = SimilarityScore.Create(id, 0.9, 1);
        var s2 = SimilarityScore.Create(id, 0.9, 1);

        s1.Should().Be(s2);
    }

    [Fact]
    public void SimilarityScore_DifferentScore_AreNotEqual()
    {
        var id = Guid.NewGuid();
        var s1 = SimilarityScore.Create(id, 0.9, 1);
        var s2 = SimilarityScore.Create(id, 0.8, 1);

        s1.Should().NotBe(s2);
    }

    [Fact]
    public void SimilarityScore_DifferentRank_AreNotEqual()
    {
        var id = Guid.NewGuid();
        var s1 = SimilarityScore.Create(id, 0.9, 1);
        var s2 = SimilarityScore.Create(id, 0.9, 2);

        s1.Should().NotBe(s2);
    }
}
