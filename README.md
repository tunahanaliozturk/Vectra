# Vectra

Production-ready semantic search infrastructure built with .NET 10, PostgreSQL, pgvector, and EF Core.

A reference architecture for vector similarity search, hybrid search (keyword + vector), and embedding pipelines in .NET.

## Features

- **Semantic Search** - Query text to embedding to pgvector cosine/L2/inner product similarity search
- **Hybrid Search** - Weighted combination of vector similarity + PostgreSQL full-text search (`ts_rank`)
- **Similar Documents** - Find documents similar to a given document by vector proximity
- **Batch Indexing** - Efficient bulk embedding generation and persistence
- **Chunked Document Indexing** - Automatic text chunking with configurable overlap and parent-child relationships
- **Pluggable Embedding Providers** - OpenAI API and local (development) providers with decorator-based caching
- **pgvector Indexes** - IVFFlat with cosine ops for fast approximate nearest neighbor search
- **Re-ranking Pipeline** - Extensible result re-ranking with score normalization
- **CQRS Architecture** - Command/Query separation via MediatR

## Tech Stack

| Technology | Purpose |
|---|---|
| .NET 10 | Runtime & SDK |
| EF Core 10 | ORM & database access |
| PostgreSQL 17 | Database |
| pgvector | Vector similarity search extension |
| MediatR | CQRS command/query dispatching |
| Minimal APIs | HTTP endpoints |
| Docker Compose | Local infrastructure |
| xUnit + FluentAssertions | Testing |
| Testcontainers | Integration testing with real PostgreSQL |

## Architecture

```
src/
├── Vectra.Domain/            Pure domain: entities, value objects, abstractions
├── Vectra.Application/       CQRS commands, queries, DTOs (MediatR handlers)
├── Vectra.Infrastructure/    Embedding providers, caching, text chunking
├── Vectra.Persistence/       EF Core DbContext, pgvector config, repositories
├── Vectra.Vector/            Search orchestration, indexing service, re-ranking
└── Vectra.Api/               Minimal API endpoints, middleware, configuration
tests/
├── Vectra.Tests.Unit/        174 unit tests
└── Vectra.Tests.Integration/ Integration tests with Testcontainers
```

### Dependency Flow

```
Api → Vector → Infrastructure → Application → Domain
                 Persistence  ↗
```

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/products/docker-desktop) (for PostgreSQL + pgvector)

### Quick Start

```bash
# 1. Start PostgreSQL with pgvector
docker-compose up -d postgres

# 2. Run the API (uses local embedding provider by default)
dotnet run --project src/Vectra.Api

# API is available at http://localhost:5000
```

### Docker Compose (Full Stack)

```bash
docker-compose up -d
```

This starts:
- **PostgreSQL 17** with pgvector extension on port `5432`
- **Vectra API** on port `5000`

## API Endpoints

### Documents

```http
POST /api/documents
Content-Type: application/json

{
  "title": "EF Core Performance",
  "content": "Entity Framework Core supports compiled queries for better performance...",
  "source": "docs",
  "metadata": { "author": "team", "category": "orm" }
}
```

```http
POST /api/documents/batch
Content-Type: application/json

{
  "items": [
    { "title": "Document 1", "content": "First document content..." },
    { "title": "Document 2", "content": "Second document content..." }
  ]
}
```

```http
DELETE /api/documents/{id}
```

### Search

**Semantic Search** - Pure vector similarity

```http
POST /api/search/semantic
Content-Type: application/json

{
  "query": "how to optimize EF Core performance",
  "topK": 5,
  "distanceMetric": "Cosine"
}
```

**Hybrid Search** - Vector similarity + keyword ranking

```http
POST /api/search/hybrid
Content-Type: application/json

{
  "query": "database optimization",
  "keyword": "index",
  "topK": 10,
  "semanticWeight": 0.7
}
```

**Similar Documents** - Find documents similar to an existing one

```http
POST /api/search/similar
Content-Type: application/json

{
  "documentId": "550e8400-e29b-41d4-a716-446655440000",
  "topK": 5
}
```

**Health Check**

```http
GET /health
```

## Configuration

### appsettings.json

```json
{
  "ConnectionStrings": {
    "VectraDb": "Host=localhost;Port=5432;Database=vectra;Username=vectra;Password=vectra"
  },
  "Embedding": {
    "Provider": "local",
    "ApiKey": "",
    "ModelName": "text-embedding-3-small",
    "Dimensions": 1536,
    "MaxBatchSize": 100
  },
  "Cache": {
    "EmbeddingCacheDurationMinutes": 60
  }
}
```

### Embedding Providers

| Provider | Config Value | Description |
|---|---|---|
| `local` | `Embedding:Provider=local` | Deterministic pseudo-random embeddings for development (no API key needed) |
| `openai` | `Embedding:Provider=openai` | OpenAI Embeddings API (requires `Embedding:ApiKey`) |

### Distance Metrics

| Metric | pgvector Operator | Description |
|---|---|---|
| `Cosine` | `<=>` | Cosine distance (default) |
| `L2` | `<->` | Euclidean distance |
| `InnerProduct` | `<#>` | Negative inner product |

## Search Pipeline

```
Query Text
    │
    ▼
┌─────────────────────┐
│  Embedding Provider  │  ← Cached with IMemoryCache
│  (OpenAI / Local)    │
└────────┬────────────┘
         │
         ▼
┌─────────────────────┐
│  pgvector Search     │  ← IVFFlat index, cosine/L2/IP
│  (+ ts_rank hybrid)  │
└────────┬────────────┘
         │
         ▼
┌─────────────────────┐
│  Re-ranking          │  ← Score normalization
└────────┬────────────┘
         │
         ▼
    Ranked Results
```

## Indexing Pipeline

```
Raw Text
    │
    ▼
┌─────────────────────┐
│  Text Chunker        │  ← Sentence-boundary aware, configurable overlap
└────────┬────────────┘
         │
         ▼
┌─────────────────────┐
│  Batch Embedding     │  ← Single API call for all chunks
└────────┬────────────┘
         │
         ▼
┌─────────────────────┐
│  PostgreSQL + pgvector│  ← Parent-child document relationships
└─────────────────────┘
```

## Database Schema

Key indexes for performance:

```sql
-- IVFFlat index for approximate nearest neighbor search
CREATE INDEX ix_documents_embedding
    ON documents USING ivfflat (embedding vector_cosine_ops)
    WITH (lists = 100);

-- GIN index for full-text search (hybrid search)
CREATE INDEX ix_documents_content_fts
    ON documents USING gin (to_tsvector('english', content));

-- B-tree index for time-based queries
CREATE INDEX ix_documents_created_at_utc
    ON documents (created_at_utc);
```

## Testing

```bash
# Run unit tests (174 tests)
dotnet test tests/Vectra.Tests.Unit

# Run integration tests (requires Docker for Testcontainers)
dotnet test tests/Vectra.Tests.Integration
```

## Project Conventions

- Central Package Management via `Directory.Packages.props`
- Shared build settings via `Directory.Build.props`
- Code style enforced via `.editorconfig`
- File-scoped namespaces throughout
- Nullable reference types enabled
- Async/await with CancellationToken propagation
- CQRS handlers as nested internal classes

## License

MIT
