CREATE TABLE workspace_directory.layer_catalog (
    workspace_id uuid NOT NULL,
    layer_id text COLLATE "C" NOT NULL,
    geometry_type text COLLATE "C" NOT NULL CHECK (geometry_type IN ('Point', 'LineString', 'Polygon')),
    source_crs text COLLATE "C" NOT NULL CHECK (source_crs IN ('EPSG:4326', 'EPSG:3857')),
    west double precision NOT NULL CHECK (west BETWEEN -180 AND 180),
    south double precision NOT NULL CHECK (south BETWEEN -90 AND 90),
    east double precision NOT NULL CHECK (east BETWEEN -180 AND 180),
    north double precision NOT NULL CHECK (north BETWEEN -90 AND 90),
    attribution_license text NOT NULL CHECK (
        char_length(attribution_license) BETWEEN 1 AND 64 AND attribution_license ~ '[^[:space:]]'
        AND attribution_license !~ '[[:cntrl:]]'
    ),
    attribution_source text NOT NULL CHECK (
        char_length(attribution_source) BETWEEN 1 AND 512 AND attribution_source ~* '^https://[^[:space:][:cntrl:]?#]+$'
    ),
    title text NOT NULL CHECK (
        char_length(title) BETWEEN 1 AND 120 AND title ~ '[^[:space:]]' AND title !~ '[[:cntrl:]]'
    ),
    description text NOT NULL CHECK (
        char_length(description) <= 1000 AND translate(description, E'\t\r\n', '') !~ '[[:cntrl:]]'
    ),
    color text COLLATE "C" NOT NULL CHECK (color ~ '^#[0-9A-Fa-f]{6}$'),
    opacity double precision NOT NULL CHECK (opacity BETWEEN 0 AND 1),
    state smallint NOT NULL DEFAULT 1 CHECK (state IN (1, 2)),
    version uuid NOT NULL DEFAULT pg_catalog.gen_random_uuid(),
    PRIMARY KEY (workspace_id, layer_id),
    FOREIGN KEY (workspace_id, layer_id) REFERENCES workspace_directory.workspace_layers (workspace_id, layer_id),
    CHECK (west <= east AND south <= north),
    CHECK (
        geometry_type = 'Point'
        OR (geometry_type = 'LineString' AND (west < east OR south < north))
        OR (geometry_type = 'Polygon' AND west < east AND south < north)
    )
);

CREATE FUNCTION workspace_directory.refresh_layer_catalog_version() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    NEW.version := pg_catalog.gen_random_uuid();
    RETURN NEW;
END;
$$;

CREATE TRIGGER layer_catalog_refresh_version
    BEFORE UPDATE ON workspace_directory.layer_catalog
    FOR EACH ROW EXECUTE FUNCTION workspace_directory.refresh_layer_catalog_version();

REVOKE ALL ON workspace_directory.layer_catalog FROM PUBLIC;
GRANT INSERT (workspace_id, layer_id) ON workspace_directory.workspace_layers TO opengeoforge_workspace_directory;
GRANT SELECT, INSERT (
    workspace_id, layer_id, geometry_type, source_crs, west, south, east, north, attribution_license, attribution_source,
    title, description, color, opacity
), UPDATE (title, description, color, opacity, state)
    ON workspace_directory.layer_catalog TO opengeoforge_workspace_directory;
