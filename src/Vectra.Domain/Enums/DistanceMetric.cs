namespace Vectra.Domain.Enums;

/// <summary>
/// Distance functions used to measure similarity between embedding vectors.
/// </summary>
public enum DistanceMetric
{
    /// <summary>
    /// Cosine similarity (1 - cosine distance). Best for normalized embeddings.
    /// </summary>
    Cosine = 0,

    /// <summary>
    /// Euclidean (L2) distance. Suitable when vector magnitude carries meaning.
    /// </summary>
    L2 = 1,

    /// <summary>
    /// Inner (dot) product. Preferred when vectors are already normalized and speed is critical.
    /// </summary>
    InnerProduct = 2
}
