-- Enable pgvector extension
CREATE EXTENSION IF NOT EXISTS vector;

-- Documents table
CREATE TABLE IF NOT EXISTS documents (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    title TEXT NOT NULL DEFAULT '',
    content TEXT NOT NULL,
    embedding vector(1536),
    source TEXT,
    metadata JSONB NOT NULL DEFAULT '{}',
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at_utc TIMESTAMPTZ,
    chunk_index INTEGER,
    parent_document_id UUID REFERENCES documents(id) ON DELETE CASCADE
);

-- IVFFlat index for cosine similarity search
CREATE INDEX IF NOT EXISTS ix_documents_embedding
    ON documents USING ivfflat (embedding vector_cosine_ops)
    WITH (lists = 100);

-- B-tree index on created_at for time-based queries
CREATE INDEX IF NOT EXISTS ix_documents_created_at_utc
    ON documents (created_at_utc);

-- GIN index for full-text search (hybrid search)
CREATE INDEX IF NOT EXISTS ix_documents_content_fts
    ON documents USING gin (to_tsvector('english', content));

-- Filtered index for chunk lookups
CREATE INDEX IF NOT EXISTS ix_documents_parent_document_id
    ON documents (parent_document_id)
    WHERE parent_document_id IS NOT NULL;

-- Search queries audit table
CREATE TABLE IF NOT EXISTS search_queries (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    query_text TEXT NOT NULL,
    query_embedding vector(1536),
    search_type TEXT NOT NULL,
    top_k INTEGER NOT NULL,
    result_count INTEGER NOT NULL,
    duration_ms DOUBLE PRECISION NOT NULL,
    created_at_utc TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_search_queries_created_at_utc
    ON search_queries (created_at_utc);
