using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector;
using Vectra.Domain.Abstractions;
using Vectra.Domain.Entities;
using Vectra.Domain.Enums;

namespace Vectra.Persistence.Repositories;

/// <summary>
/// Implements vector similarity search operations against PostgreSQL with pgvector.
/// Uses raw SQL to leverage pgvector distance operators that EF Core cannot express via LINQ.
/// </summary>
internal sealed class VectorSearchRepository : IVectorSearchRepository
{
    private readonly VectraDbContext _context;

    public VectorSearchRepository(VectraDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(Document Document, double Score)>> SearchByVectorAsync(
        float[] queryVector,
        int topK,
        DistanceMetric metric,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(queryVector);
        ArgumentOutOfRangeException.ThrowIfLessThan(topK, 1);

        var (distanceOperator, scoreTransform) = GetDistanceConfig(metric);

        var sql = $"""
            SELECT d."Id", d."Title", d."Content", d."Embedding", d."Source",
                   d."Metadata", d."CreatedAtUtc", d."UpdatedAtUtc",
                   d."ChunkIndex", d."ParentDocumentId",
                   (d."Embedding" {distanceOperator} @queryVector::vector) AS distance
            FROM documents d
            WHERE d."Embedding" IS NOT NULL
            ORDER BY distance
            LIMIT @topK
            """;

        var pgVector = new Vector(queryVector);

        var parameters = new NpgsqlParameter[]
        {
            new("@queryVector", pgVector),
            new("@topK", topK)
        };

        var results = new List<(Document, double)>();

        await using var command = _context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddRange(parameters);

        await _context.Database.OpenConnectionAsync(ct);
        try
        {
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var document = MapDocument(reader);
                var distance = reader.GetDouble(reader.GetOrdinal("distance"));
                results.Add((document, scoreTransform(distance)));
            }
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(Document Document, double Score)>> HybridSearchAsync(
        float[] queryVector,
        string keyword,
        int topK,
        double semanticWeight,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(queryVector);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyword);
        ArgumentOutOfRangeException.ThrowIfLessThan(topK, 1);

        if (semanticWeight is < 0.0 or > 1.0)
            throw new ArgumentOutOfRangeException(nameof(semanticWeight), "Semantic weight must be between 0.0 and 1.0.");

        var keywordWeight = 1.0 - semanticWeight;

        // Hybrid scoring: weighted combination of cosine similarity and full-text rank.
        // Cosine similarity = 1 - cosine distance.
        // ts_rank is normalized to [0,1] range using normalization flag 32.
        var sql = """
            SELECT d."Id", d."Title", d."Content", d."Embedding", d."Source",
                   d."Metadata", d."CreatedAtUtc", d."UpdatedAtUtc",
                   d."ChunkIndex", d."ParentDocumentId",
                   (
                       @semanticWeight * (1.0 - (d."Embedding" <=> @queryVector::vector)) +
                       @keywordWeight  * ts_rank(to_tsvector('english', d."Content"), plainto_tsquery('english', @keyword), 32)
                   ) AS score
            FROM documents d
            WHERE d."Embedding" IS NOT NULL
              AND (
                  to_tsvector('english', d."Content") @@ plainto_tsquery('english', @keyword)
                  OR d."Embedding" <=> @queryVector::vector < 1.0
              )
            ORDER BY score DESC
            LIMIT @topK
            """;

        var pgVector = new Vector(queryVector);

        var parameters = new NpgsqlParameter[]
        {
            new("@queryVector", pgVector),
            new("@keyword", keyword),
            new("@topK", topK),
            new("@semanticWeight", semanticWeight),
            new("@keywordWeight", keywordWeight)
        };

        var results = new List<(Document, double)>();

        await using var command = _context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddRange(parameters);

        await _context.Database.OpenConnectionAsync(ct);
        try
        {
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var document = MapDocument(reader);
                var score = reader.GetDouble(reader.GetOrdinal("score"));
                results.Add((document, score));
            }
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(Document Document, double Score)>> FindSimilarAsync(
        Guid documentId,
        int topK,
        CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(topK, 1);

        var sourceDocument = await _context.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == documentId, ct)
            ?? throw new InvalidOperationException($"Document with id '{documentId}' was not found.");

        if (sourceDocument.Embedding is null)
            throw new InvalidOperationException($"Document '{documentId}' does not have an embedding.");

        var sql = """
            SELECT d."Id", d."Title", d."Content", d."Embedding", d."Source",
                   d."Metadata", d."CreatedAtUtc", d."UpdatedAtUtc",
                   d."ChunkIndex", d."ParentDocumentId",
                   (d."Embedding" <=> @queryVector::vector) AS distance
            FROM documents d
            WHERE d."Embedding" IS NOT NULL
              AND d."Id" != @excludeId
            ORDER BY distance
            LIMIT @topK
            """;

        var pgVector = new Vector(sourceDocument.Embedding);

        var parameters = new NpgsqlParameter[]
        {
            new("@queryVector", pgVector),
            new("@excludeId", documentId),
            new("@topK", topK)
        };

        var results = new List<(Document, double)>();

        await using var command = _context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddRange(parameters);

        await _context.Database.OpenConnectionAsync(ct);
        try
        {
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var document = MapDocument(reader);
                var distance = reader.GetDouble(reader.GetOrdinal("distance"));
                results.Add((document, 1.0 - distance)); // cosine similarity
            }
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }

        return results;
    }

    /// <summary>
    /// Returns the pgvector distance operator and a function to convert raw distance to a similarity score.
    /// </summary>
    private static (string Operator, Func<double, double> ScoreTransform) GetDistanceConfig(DistanceMetric metric)
    {
        return metric switch
        {
            DistanceMetric.Cosine => ("<=>", distance => 1.0 - distance),
            DistanceMetric.L2 => ("<->", distance => 1.0 / (1.0 + distance)),
            DistanceMetric.InnerProduct => ("<#>", distance => -distance), // <#> returns negative inner product
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Unsupported distance metric.")
        };
    }

    /// <summary>
    /// Maps a <see cref="System.Data.Common.DbDataReader"/> row to a <see cref="Document"/> entity.
    /// </summary>
    private static Document MapDocument(System.Data.Common.DbDataReader reader)
    {
        var embeddingOrdinal = reader.GetOrdinal("Embedding");
        float[]? embedding = null;

        if (!reader.IsDBNull(embeddingOrdinal))
        {
            var pgVector = reader.GetFieldValue<Vector>(embeddingOrdinal);
            embedding = pgVector.ToArray();
        }

        var metadataOrdinal = reader.GetOrdinal("Metadata");
        var metadataJson = reader.IsDBNull(metadataOrdinal)
            ? "{}"
            : reader.GetString(metadataOrdinal);

        var metadata = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(metadataJson)
                       ?? new Dictionary<string, string>();

        var sourceOrdinal = reader.GetOrdinal("Source");
        var updatedAtOrdinal = reader.GetOrdinal("UpdatedAtUtc");
        var chunkIndexOrdinal = reader.GetOrdinal("ChunkIndex");
        var parentDocIdOrdinal = reader.GetOrdinal("ParentDocumentId");

        return new Document
        {
            Id = reader.GetGuid(reader.GetOrdinal("Id")),
            Title = reader.GetString(reader.GetOrdinal("Title")),
            Content = reader.GetString(reader.GetOrdinal("Content")),
            Embedding = embedding,
            Source = reader.IsDBNull(sourceOrdinal) ? null : reader.GetString(sourceOrdinal),
            Metadata = metadata,
            CreatedAtUtc = reader.GetDateTime(reader.GetOrdinal("CreatedAtUtc")),
            UpdatedAtUtc = reader.IsDBNull(updatedAtOrdinal) ? null : reader.GetDateTime(updatedAtOrdinal),
            ChunkIndex = reader.IsDBNull(chunkIndexOrdinal) ? null : reader.GetInt32(chunkIndexOrdinal),
            ParentDocumentId = reader.IsDBNull(parentDocIdOrdinal) ? null : reader.GetGuid(parentDocIdOrdinal)
        };
    }
}
