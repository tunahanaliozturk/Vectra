using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pgvector;
using Vectra.Domain.Entities;

namespace Vectra.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the <see cref="SearchQuery"/> audit entity.
/// </summary>
internal sealed class SearchQueryConfiguration : IEntityTypeConfiguration<SearchQuery>
{
    public void Configure(EntityTypeBuilder<SearchQuery> builder)
    {
        builder.ToTable("search_queries");

        builder.HasKey(sq => sq.Id);

        builder.Property(sq => sq.Id)
            .ValueGeneratedNever();

        builder.Property(sq => sq.QueryText)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(sq => sq.QueryEmbedding)
            .HasColumnType("vector(1536)")
            .HasConversion(
                v => v == null ? null : new Vector(v),
                v => v == null ? null : v.ToArray());

        builder.Property(sq => sq.SearchType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(50);

        builder.Property(sq => sq.TopK)
            .IsRequired();

        builder.Property(sq => sq.ResultCount)
            .IsRequired();

        builder.Property(sq => sq.DurationMs)
            .IsRequired();

        builder.Property(sq => sq.CreatedAtUtc)
            .IsRequired();

        // Index for querying search history by time.
        builder.HasIndex(sq => sq.CreatedAtUtc)
            .HasDatabaseName("ix_search_queries_created_at_utc");

        // Index for filtering by search type.
        builder.HasIndex(sq => sq.SearchType)
            .HasDatabaseName("ix_search_queries_search_type");
    }
}
