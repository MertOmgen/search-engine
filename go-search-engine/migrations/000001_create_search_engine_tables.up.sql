CREATE EXTENSION IF NOT EXISTS pgcrypto;

CREATE TABLE go_providers (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL,
    code text NOT NULL UNIQUE,
    base_url text NOT NULL,
    is_active boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX go_providers_active_idx ON go_providers (is_active, code);

CREATE TABLE go_contents (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    provider_id uuid NOT NULL REFERENCES go_providers (id) ON DELETE CASCADE,
    external_id text NOT NULL,
    title text NOT NULL,
    description text NOT NULL,
    type text NOT NULL,
    published_at timestamptz NOT NULL,
    views bigint NOT NULL DEFAULT 0,
    likes bigint NOT NULL DEFAULT 0,
    reading_time integer NOT NULL DEFAULT 0,
    reactions bigint NOT NULL DEFAULT 0,
    comments bigint NOT NULL DEFAULT 0,
    score_base double precision NOT NULL DEFAULT 0,
    score_freshness double precision NOT NULL DEFAULT 0,
    score_interaction double precision NOT NULL DEFAULT 0,
    score_final double precision NOT NULL DEFAULT 0,
    score_scored_at timestamptz NOT NULL,
    tags text[] NOT NULL DEFAULT '{}',
    raw_payload text NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (provider_id, external_id)
);

CREATE INDEX go_contents_provider_idx ON go_contents (provider_id);
CREATE INDEX go_contents_type_score_idx ON go_contents (type, score_final DESC);
CREATE INDEX go_contents_published_at_idx ON go_contents (published_at DESC);
CREATE INDEX go_contents_tags_idx ON go_contents USING gin (tags);

CREATE TABLE go_provider_sync_runs (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    provider_id uuid NOT NULL REFERENCES go_providers (id) ON DELETE CASCADE,
    started_at timestamptz NOT NULL,
    completed_at timestamptz NOT NULL,
    status text NOT NULL,
    total_items integer NOT NULL DEFAULT 0,
    succeeded_items integer NOT NULL DEFAULT 0,
    failed_items integer NOT NULL DEFAULT 0,
    error_message text NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX go_provider_sync_runs_started_at_idx ON go_provider_sync_runs (started_at DESC);
CREATE INDEX go_provider_sync_runs_provider_idx ON go_provider_sync_runs (provider_id, started_at DESC);
