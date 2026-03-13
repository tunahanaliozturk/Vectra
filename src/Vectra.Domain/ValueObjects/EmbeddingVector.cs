namespace Vectra.Domain.ValueObjects;

/// <summary>
/// Immutable value object wrapping a dense embedding vector and providing
/// common vector operations used during similarity search.
/// </summary>
/// <param name="Values">The raw floating-point vector produced by an embedding model.</param>
public sealed record EmbeddingVector(float[] Values)
{
    /// <summary>
    /// The dimensionality (length) of the embedding vector.
    /// </summary>
    public int Dimension => Values.Length;

    /// <summary>
    /// Computes the cosine similarity between two float arrays.
    /// </summary>
    /// <returns>
    /// A value in the range [-1, 1] where 1 means identical direction,
    /// 0 means orthogonal, and -1 means opposite direction.
    /// Returns 0 when either vector has zero magnitude.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when either argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the vectors have different lengths.</exception>
    public static double CosineSimilarity(float[] a, float[] b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        if (a.Length != b.Length)
            throw new ArgumentException(
                $"Vector dimensions must match. Got {a.Length} and {b.Length}.",
                nameof(b));

        double dot = 0.0;
        double normA = 0.0;
        double normB = 0.0;

        for (int i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            normA += (double)a[i] * a[i];
            normB += (double)b[i] * b[i];
        }

        double denominator = Math.Sqrt(normA) * Math.Sqrt(normB);

        return denominator == 0.0 ? 0.0 : dot / denominator;
    }
}
