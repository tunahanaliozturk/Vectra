using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pgvector;
using Vectra.Domain.Entities;

namespace Vectra.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="Document"/> entity.
/// Maps to the "documents" table with pgvector embedding column and full-text search support.
/// </summary>
internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .ValueGeneratedNever();

        builder.Property(d => d.Title)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(d => d.Content)
            .IsRequired();

        builder.Property(d => d.Embedding)
            .HasColumnType("vector(1536)")
            .HasConversion(
                v => v == null ? null : new Vector(v),
                v => v == null ? null : v.ToArray());

        builder.Property(d => d.Source)
            .HasMaxLength(2048);

        builder.Property(d => d.Metadata)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(d => d.CreatedAtUtc)
            .IsRequired();

        builder.Property(d => d.UpdatedAtUtc);

        builder.Property(d => d.ChunkIndex);

        builder.Property(d => d.ParentDocumentId);

        // B-tree index for temporal queries and ordering.
        builder.HasIndex(d => d.CreatedAtUtc)
            .HasDatabaseName("ix_documents_created_at_utc");

        // IVFFlat index for vector similarity search with cosine distance.
        builder.HasIndex(d => d.Embedding)
            .HasDatabaseName("ix_documents_embedding")
            .HasMethod("ivfflat")
            .HasOperators("vector_cosine_ops");

        // GIN index on content for full-text keyword search (hybrid search component).
        builder.HasIndex(d => d.Content)
            .HasDatabaseName("ix_documents_content_fts")
            .HasMethod("gin")
            .IsTsVectorExpressionIndex("english");

        // Index for efficient parent-child lookups when working with chunked documents.
        builder.HasIndex(d => d.ParentDocumentId)
            .HasDatabaseName("ix_documents_parent_document_id")
            .HasFilter("\"ParentDocumentId\" IS NOT NULL");
    }
}
