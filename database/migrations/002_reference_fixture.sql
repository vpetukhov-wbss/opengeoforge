-- Hand-authored synthetic CC0 fixture; see database/fixtures/README.md.
INSERT INTO features.reference_sources
    (id, title, source_uri, license_spdx, source_srid, coordinate_order, dimensions)
VALUES ('opengeoforge.synthetic.v1', 'OpenGeoForge synthetic Sofia fixture',
    'https://github.com/vpetukhov-wbss/opengeoforge/tree/main/database/fixtures',
    'CC0-1.0', 4326, 'longitude,latitude', 2);

INSERT INTO features.reference_points (id, name, source_id, geom)
VALUES ('00000000-0000-4000-8000-000000000001', 'Sofia verification point', 'opengeoforge.synthetic.v1',
    public.ST_GeomFromText('POINT(23.3219 42.6977)', 4326));
INSERT INTO features.reference_lines (id, name, source_id, geom)
VALUES ('00000000-0000-4000-8000-000000000002', 'Synthetic verification line', 'opengeoforge.synthetic.v1',
    public.ST_GeomFromText('LINESTRING(23.3209 42.6972,23.3219 42.6977,23.3229 42.6982)', 4326));
INSERT INTO features.reference_polygons (id, name, source_id, geom)
VALUES ('00000000-0000-4000-8000-000000000003', 'Synthetic verification area', 'opengeoforge.synthetic.v1',
    public.ST_GeomFromText('POLYGON((23.3199 42.6962,23.3239 42.6962,23.3239 42.6992,23.3199 42.6992,23.3199 42.6962))', 4326));

ANALYZE features.reference_points;
ANALYZE features.reference_lines;
ANALYZE features.reference_polygons;
