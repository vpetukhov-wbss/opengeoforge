-- A fixed-size index key accommodates the full UTF-8 identity limits.
-- The separator is excluded from both identity fields by their control character checks.
CREATE FUNCTION workspace_directory.member_identity_key(issuer text, subject text) RETURNS bytea
LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE
RETURN pg_catalog.sha256(pg_catalog.convert_to(issuer || pg_catalog.chr(31) || subject, 'UTF8'));

CREATE TABLE workspace_directory.members (
    member_id uuid PRIMARY KEY DEFAULT pg_catalog.gen_random_uuid(),
    workspace_id uuid NOT NULL REFERENCES workspace_directory.workspaces (workspace_id),
    issuer text COLLATE "C" NOT NULL CHECK (
        char_length(issuer) BETWEEN 1 AND 1024 AND issuer ~* '^https://[^[:space:]@?#]+$'
        AND issuer !~ '[[:cntrl:]]'
    ),
    subject text COLLATE "C" NOT NULL CHECK (
        char_length(subject) BETWEEN 1 AND 256 AND subject ~ '[^[:space:]]'
        AND subject !~ '[[:cntrl:]]'
    ),
    role smallint NOT NULL CHECK (role IN (1, 2)),
    identity_key bytea GENERATED ALWAYS AS (workspace_directory.member_identity_key(issuer, subject)) STORED,
    UNIQUE (workspace_id, identity_key),
    UNIQUE (workspace_id, member_id)
);

CREATE INDEX workspace_administrator_identity
    ON workspace_directory.members (identity_key, workspace_id)
    WHERE role = 2;

CREATE TABLE workspace_directory.workspace_layers (
    layer_id text COLLATE "C" PRIMARY KEY CHECK (
        char_length(layer_id) BETWEEN 1 AND 64 AND layer_id ~ '^[a-z][a-z0-9]*(-[a-z0-9]+)*$'
        AND layer_id NOT IN ('reference-points', 'reference-lines', 'reference-polygons')
    ),
    workspace_id uuid NOT NULL REFERENCES workspace_directory.workspaces (workspace_id),
    UNIQUE (workspace_id, layer_id)
);

CREATE TABLE workspace_directory.layer_grants (
    workspace_id uuid NOT NULL,
    layer_id text COLLATE "C" NOT NULL,
    member_id uuid NOT NULL,
    operation smallint NOT NULL CHECK (operation IN (0, 1, 2, 3)),
    PRIMARY KEY (workspace_id, layer_id, member_id, operation),
    FOREIGN KEY (workspace_id, layer_id) REFERENCES workspace_directory.workspace_layers (workspace_id, layer_id),
    FOREIGN KEY (workspace_id, member_id) REFERENCES workspace_directory.members (workspace_id, member_id) ON DELETE CASCADE
);

CREATE INDEX layer_grants_member ON workspace_directory.layer_grants (workspace_id, member_id);

REVOKE ALL ON workspace_directory.members, workspace_directory.workspace_layers, workspace_directory.layer_grants FROM PUBLIC;
REVOKE ALL ON FUNCTION workspace_directory.member_identity_key(text, text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION workspace_directory.member_identity_key(text, text) TO opengeoforge_workspace_directory;
GRANT SELECT, INSERT (workspace_id, issuer, subject, role), DELETE ON workspace_directory.members TO opengeoforge_workspace_directory;
GRANT SELECT ON workspace_directory.workspace_layers TO opengeoforge_workspace_directory;
GRANT SELECT, INSERT (workspace_id, layer_id, member_id, operation), DELETE
    ON workspace_directory.layer_grants TO opengeoforge_workspace_directory;
