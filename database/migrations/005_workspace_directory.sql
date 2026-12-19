CREATE TABLE workspace_directory.workspaces (
    workspace_id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    slug text COLLATE "C" NOT NULL CONSTRAINT workspaces_slug_key UNIQUE CHECK (
        char_length(slug) BETWEEN 1 AND 64 AND slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'
    ),
    display_name text NOT NULL CHECK (
        char_length(display_name) BETWEEN 1 AND 120 AND display_name ~ '[^[:space:]]'
        AND display_name !~ '[[:cntrl:]]'
    ),
    description text CHECK (
        char_length(description) <= 1000 AND translate(description, E'\t\r\n', '') !~ '[[:cntrl:]]'
    ),
    state smallint NOT NULL DEFAULT 1 CHECK (state IN (1, 2)),
    version uuid NOT NULL DEFAULT gen_random_uuid(),
    created_at timestamptz NOT NULL DEFAULT statement_timestamp(),
    updated_at timestamptz NOT NULL DEFAULT statement_timestamp()
);

CREATE FUNCTION workspace_directory.refresh_workspace_version() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    NEW.version := pg_catalog.gen_random_uuid();
    NEW.updated_at := GREATEST(OLD.updated_at, pg_catalog.statement_timestamp());
    RETURN NEW;
END;
$$;

CREATE TRIGGER workspace_refresh_version
    BEFORE UPDATE ON workspace_directory.workspaces
    FOR EACH ROW EXECUTE FUNCTION workspace_directory.refresh_workspace_version();

REVOKE ALL ON workspace_directory.workspaces FROM PUBLIC;
GRANT USAGE ON SCHEMA workspace_directory TO opengeoforge_workspace_directory;
GRANT SELECT, INSERT (slug, display_name, description), UPDATE (slug, display_name, description, state)
    ON workspace_directory.workspaces TO opengeoforge_workspace_directory;
