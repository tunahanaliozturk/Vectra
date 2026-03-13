using FluentAssertions;
using Vectra.Domain.ValueObjects;

namespace Vectra.Tests.Unit.Domain;

public sealed class EmbeddingVectorTests
{
    // -------------------------------------------------------------------------
    // Dimension property
    // -------------------------------------------------------------------------

    [Fact]
    public void Dimension_ReflectsArrayLength()
    {
        var values = new float[] { 1f, 2f, 3f };
        var vector = new EmbeddingVector(values);

        vector.Dimension.Should().Be(3);
    }

    [Fact]
    public void Dimension_IsZero_ForEmptyArray()
    {
        var vector = new EmbeddingVector(Array.Empty<float>());

        vector.Dimension.Should().Be(0);
    }

    // -------------------------------------------------------------------------
    // CosineSimilarity — happy paths
    // -------------------------------------------------------------------------

    [Fact]
    public void CosineSimilarity_IdenticalVectors_ReturnsOne()
    {
        var a = new float[] { 1f, 0f, 0f };

        var result = EmbeddingVector.CosineSimilarity(a, a);

        result.Should().BeApproximately(1.0, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_OppositeVectors_ReturnsNegativeOne()
    {
        var a = new float[] { 1f, 0f, 0f };
        var b = new float[] { -1f, 0f, 0f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(-1.0, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_OrthogonalVectors_ReturnsZero()
    {
        var a = new float[] { 1f, 0f };
        var b = new float[] { 0f, 1f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(0.0, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_IsSymmetric()
    {
        var a = new float[] { 1f, 2f, 3f };
        var b = new float[] { 4f, 5f, 6f };

        var ab = EmbeddingVector.CosineSimilarity(a, b);
        var ba = EmbeddingVector.CosineSimilarity(b, a);

        ab.Should().BeApproximately(ba, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_ScaledVector_IsUnaffectedByMagnitude()
    {
        // Cosine similarity only depends on direction, not magnitude.
        var a = new float[] { 1f, 2f, 3f };
        var b = new float[] { 2f, 4f, 6f }; // same direction as a, 2× magnitude

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(1.0, precision: 1e-6);
    }

    [Fact]
    public void CosineSimilarity_ReturnsCorrectValue_ForKnownVectors()
    {
        // dot(a,b) = 1*1 + 1*1 = 2, |a|=|b|=sqrt(2), similarity = 2/2 = 1.0
        var a = new float[] { 1f, 1f };
        var b = new float[] { 1f, 1f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(1.0, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_45Degrees_ReturnsExpectedValue()
    {
        // A 45-degree angle between unit vectors → cos(45°) ≈ 0.7071
        var a = new float[] { 1f, 0f };
        var b = new float[] { 1f, 1f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(1.0 / Math.Sqrt(2.0), precision: 1e-6);
    }

    // -------------------------------------------------------------------------
    // CosineSimilarity — zero-magnitude vectors
    // -------------------------------------------------------------------------

    [Fact]
    public void CosineSimilarity_ZeroVectorA_ReturnsZero()
    {
        // Per spec: returns 0 when either vector has zero magnitude.
        var zero = new float[] { 0f, 0f, 0f };
        var b = new float[] { 1f, 2f, 3f };

        var result = EmbeddingVector.CosineSimilarity(zero, b);

        result.Should().Be(0.0);
    }

    [Fact]
    public void CosineSimilarity_ZeroVectorB_ReturnsZero()
    {
        var a = new float[] { 1f, 2f, 3f };
        var zero = new float[] { 0f, 0f, 0f };

        var result = EmbeddingVector.CosineSimilarity(a, zero);

        result.Should().Be(0.0);
    }

    [Fact]
    public void CosineSimilarity_BothZeroVectors_ReturnsZero()
    {
        var zero = new float[] { 0f, 0f };

        var result = EmbeddingVector.CosineSimilarity(zero, zero);

        result.Should().Be(0.0);
    }

    // -------------------------------------------------------------------------
    // CosineSimilarity — single-element vectors
    // -------------------------------------------------------------------------

    [Fact]
    public void CosineSimilarity_SingleElement_SameSign_ReturnsOne()
    {
        var a = new float[] { 5f };
        var b = new float[] { 3f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(1.0, precision: 1e-9);
    }

    [Fact]
    public void CosineSimilarity_SingleElement_OppositeSign_ReturnsNegativeOne()
    {
        var a = new float[] { 5f };
        var b = new float[] { -3f };

        var result = EmbeddingVector.CosineSimilarity(a, b);

        result.Should().BeApproximately(-1.0, precision: 1e-9);
    }

    // -------------------------------------------------------------------------
    // CosineSimilarity — argument validation
    // -------------------------------------------------------------------------

    [Fact]
    public void CosineSimilarity_NullA_ThrowsArgumentNullException()
    {
        var b = new float[] { 1f, 2f };

        var act = () => EmbeddingVector.CosineSimilarity(null!, b);

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("a");
    }

    [Fact]
    public void CosineSimilarity_NullB_ThrowsArgumentNullException()
    {
        var a = new float[] { 1f, 2f };

        var act = () => EmbeddingVector.CosineSimilarity(a, null!);

        act.Should().Throw<ArgumentNullException>()
            .WithParameterName("b");
    }

    [Fact]
    public void CosineSimilarity_DifferentDimensions_ThrowsArgumentException()
    {
        var a = new float[] { 1f, 2f, 3f };
        var b = new float[] { 1f, 2f };

        var act = () => EmbeddingVector.CosineSimilarity(a, b);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("b");
    }

    [Fact]
    public void CosineSimilarity_BothEmpty_ReturnsZero()
    {
        // Both arrays have length 0 → denominator is 0 → returns 0.
        var result = EmbeddingVector.CosineSimilarity([], []);

        result.Should().Be(0.0);
    }

    // -------------------------------------------------------------------------
    // Record equality (value semantics)
    // -------------------------------------------------------------------------

    [Fact]
    public void EmbeddingVector_RecordEquality_SameArray_AreEqual()
    {
        var values = new float[] { 1f, 2f, 3f };
        var v1 = new EmbeddingVector(values);
        var v2 = new EmbeddingVector(values);

        v1.Should().Be(v2);
    }
}
