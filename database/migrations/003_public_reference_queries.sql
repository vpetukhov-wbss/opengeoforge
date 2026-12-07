-- Explicit anonymous publication boundary: only the reviewed synthetic CC0 source.
-- Owner-privilege security-barrier views; the query login cannot read base tables.
CREATE VIEW api_reference.reference_points WITH (security_barrier = true) AS
    SELECT f.id, f.name, f.version, f.geom
    FROM features.reference_points f JOIN features.reference_sources s ON s.id = f.source_id
    WHERE s.id = 'opengeoforge.synthetic.v1' AND s.license_spdx = 'CC0-1.0'
        AND s.source_srid = 4326 AND s.dimensions = 2 AND s.coordinate_order = 'longitude,latitude';
CREATE VIEW api_reference.reference_lines WITH (security_barrier = true) AS
    SELECT f.id, f.name, f.version, f.geom
    FROM features.reference_lines f JOIN features.reference_sources s ON s.id = f.source_id
    WHERE s.id = 'opengeoforge.synthetic.v1' AND s.license_spdx = 'CC0-1.0'
        AND s.source_srid = 4326 AND s.dimensions = 2 AND s.coordinate_order = 'longitude,latitude';
CREATE VIEW api_reference.reference_polygons WITH (security_barrier = true) AS
    SELECT f.id, f.name, f.version, f.geom
    FROM features.reference_polygons f JOIN features.reference_sources s ON s.id = f.source_id
    WHERE s.id = 'opengeoforge.synthetic.v1' AND s.license_spdx = 'CC0-1.0'
        AND s.source_srid = 4326 AND s.dimensions = 2 AND s.coordinate_order = 'longitude,latitude';
GRANT SELECT ON api_reference.reference_points, api_reference.reference_lines,
    api_reference.reference_polygons TO opengeoforge_query_reader;
