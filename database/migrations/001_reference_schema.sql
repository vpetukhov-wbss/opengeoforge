CREATE TABLE features.reference_sources (
    id text PRIMARY KEY,
    title text NOT NULL,
    source_uri text NOT NULL,
    license_spdx text NOT NULL,
    source_srid integer NOT NULL CHECK (source_srid = 4326),
    coordinate_order text NOT NULL CHECK (coordinate_order = 'longitude,latitude'),
    dimensions integer NOT NULL CHECK (dimensions = 2)
);

CREATE TABLE features.reference_points (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    source_id text NOT NULL REFERENCES features.reference_sources(id),
    version uuid NOT NULL DEFAULT gen_random_uuid(),
    geom public.geometry(Point, 4326) NOT NULL,
    CONSTRAINT point_valid CHECK (NOT public.ST_IsEmpty(geom) AND public.ST_IsValid(geom, 0)
        AND public.ST_CoveredBy(geom, public.ST_MakeEnvelope(-180, -90, 180, 90, 4326)))
);
CREATE TABLE features.reference_lines (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    source_id text NOT NULL REFERENCES features.reference_sources(id),
    version uuid NOT NULL DEFAULT gen_random_uuid(),
    geom public.geometry(LineString, 4326) NOT NULL,
    CONSTRAINT line_valid CHECK (NOT public.ST_IsEmpty(geom) AND public.ST_IsValid(geom, 0)
        AND public.ST_NPoints(geom) <= 10000
        AND public.ST_CoveredBy(geom, public.ST_MakeEnvelope(-180, -90, 180, 90, 4326)))
);
CREATE TABLE features.reference_polygons (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (length(name) BETWEEN 1 AND 200),
    source_id text NOT NULL REFERENCES features.reference_sources(id),
    version uuid NOT NULL DEFAULT gen_random_uuid(),
    geom public.geometry(Polygon, 4326) NOT NULL,
    CONSTRAINT polygon_valid CHECK (NOT public.ST_IsEmpty(geom) AND public.ST_IsValid(geom, 0)
        AND public.ST_NPoints(geom) <= 10000
        AND public.ST_CoveredBy(geom, public.ST_MakeEnvelope(-180, -90, 180, 90, 4326)))
);
CREATE INDEX reference_points_geom_gix ON features.reference_points USING gist (geom);
CREATE INDEX reference_lines_geom_gix ON features.reference_lines USING gist (geom);
CREATE INDEX reference_polygons_geom_gix ON features.reference_polygons USING gist (geom);

-- The writer cannot set version on INSERT/UPDATE. Every UPDATE gets a fresh token.
-- Application slices must still use WHERE id = ... AND version = <expected>.
CREATE FUNCTION features.refresh_version() RETURNS trigger
LANGUAGE plpgsql SET search_path = pg_catalog AS $$
BEGIN
    NEW.version := gen_random_uuid();
    RETURN NEW;
END;
$$;
CREATE TRIGGER refresh_version BEFORE UPDATE ON features.reference_points
    FOR EACH ROW EXECUTE FUNCTION features.refresh_version();
CREATE TRIGGER refresh_version BEFORE UPDATE ON features.reference_lines
    FOR EACH ROW EXECUTE FUNCTION features.refresh_version();
CREATE TRIGGER refresh_version BEFORE UPDATE ON features.reference_polygons
    FOR EACH ROW EXECUTE FUNCTION features.refresh_version();

GRANT SELECT ON features.reference_sources, features.reference_points,
    features.reference_lines, features.reference_polygons TO opengeoforge_app_writer;
GRANT INSERT (id, name, source_id, geom), UPDATE (name, geom), DELETE
    ON features.reference_points, features.reference_lines, features.reference_polygons TO opengeoforge_app_writer;
GRANT EXECUTE ON FUNCTION features.refresh_version() TO opengeoforge_app_writer;

-- Owner-privilege views expose only approved layers. No blanket future-table grant.
CREATE VIEW rendering.reference_points AS
    SELECT id, name, source_id, version, geom FROM features.reference_points;
CREATE VIEW rendering.reference_lines AS
    SELECT id, name, source_id, version, geom FROM features.reference_lines;
CREATE VIEW rendering.reference_polygons AS
    SELECT id, name, source_id, version, geom FROM features.reference_polygons;
GRANT SELECT ON rendering.reference_points, rendering.reference_lines,
    rendering.reference_polygons TO opengeoforge_render_reader;
