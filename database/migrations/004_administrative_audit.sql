CREATE TABLE administrative_audit.events (
    event_id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    recorded_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    schema_version smallint NOT NULL DEFAULT 1 CHECK (schema_version = 1),
    actor_issuer text NOT NULL CHECK (
        char_length(actor_issuer) <= 1024 AND actor_issuer ~* '^https://[^[:space:]@?#]+$'
        AND actor_issuer !~ '[[:cntrl:]]'
    ),
    actor_subject text NOT NULL CHECK (
        char_length(actor_subject) BETWEEN 1 AND 256 AND btrim(actor_subject) <> ''
        AND actor_subject !~ '[[:cntrl:]]'
    ),
    action_code text NOT NULL CHECK (
        char_length(action_code) <= 64 AND action_code COLLATE "C" ~ '^[a-z][a-z0-9]*(\.[a-z][a-z0-9]*)+$'
    ),
    resource_id text NOT NULL CHECK (resource_id COLLATE "C" ~ '^[A-Za-z0-9][A-Za-z0-9_-]{0,127}$'),
    workspace_id text COLLATE "C" CHECK (
        char_length(workspace_id) <= 64 AND workspace_id ~ '^[a-z0-9]+(-[a-z0-9]+)*$'
    ),
    outcome smallint NOT NULL CHECK (outcome IN (1, 2, 3)),
    correlation_id text NOT NULL CHECK (correlation_id COLLATE "C" ~ '^[A-Za-z0-9][A-Za-z0-9:_-]{0,127}$')
);

CREATE INDEX audit_events_workspace_event_idx
    ON administrative_audit.events (workspace_id, event_id DESC)
    WHERE workspace_id IS NOT NULL;

REVOKE ALL ON administrative_audit.events FROM PUBLIC;
GRANT USAGE ON SCHEMA administrative_audit TO opengeoforge_audit_writer, opengeoforge_audit_reader;
GRANT INSERT (actor_issuer, actor_subject, action_code, resource_id, workspace_id, outcome, correlation_id)
    ON administrative_audit.events TO opengeoforge_audit_writer;
GRANT SELECT ON administrative_audit.events TO opengeoforge_audit_reader;
