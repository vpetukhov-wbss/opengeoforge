using GeoGateway.Api.Features.FeatureQueries.Pagination;
using GeoGateway.Api.Features.FeatureQueries.Requests;
using GeoGateway.Api.Features.FeatureQueries.Rules;
using Npgsql;
using NpgsqlTypes;

namespace GeoGateway.Api.Features.FeatureQueries.Data;

internal static class FeatureQuerySql
{
    internal static NpgsqlCommand Create(NpgsqlDataSource dataSource, FeatureQuery query)
    {
        // These are constants chosen after publication lookup; no client-supplied SQL identifiers.
        var view = query.LayerId switch
        {
            "reference-points" => "api_reference.reference_points",
            "reference-lines" => "api_reference.reference_lines",
            "reference-polygons" => "api_reference.reference_polygons",
            _ => throw new InvalidOperationException("Layer has no approved query mapping.")
        };
        var selection = query.Operation == FeatureOperation.Detail
            ? "id = @id"
            : "public.ST_Intersects(geom, public.ST_MakeEnvelope(@west,@south,@east,@north,4326)) AND (@after IS NULL OR id > @after) AND (@name IS NULL OR name = @name)";
        if (query.Operation == FeatureOperation.Identify)
        {
            // Geography measures metres on WGS 84, never distances in degree coordinates.
            selection += " AND public.ST_DWithin(geom::public.geography, public.ST_SetSRID(public.ST_Point(@longitude,@latitude),4326)::public.geography, @radius)";
        }
        var command = dataSource.CreateCommand($"""
            WITH candidates AS MATERIALIZED (
                SELECT id, name, version, geom, public.ST_NPoints(geom) AS vertices
                FROM {view} WHERE {selection}
                ORDER BY id LIMIT @take
            ), page AS MATERIALIZED (
                SELECT *, row_number() OVER (ORDER BY id) AS ordinal FROM candidates
            ), budget AS (
                SELECT COALESCE(sum(vertices) FILTER (WHERE ordinal <= @limit),0) AS vertices FROM page
            )
            SELECT id, name, version, page.vertices,
                CASE WHEN page.ordinal <= @limit AND budget.vertices <= @vertices
                    THEN public.ST_AsGeoJSON(public.ST_ForcePolygonCCW(public.ST_Transform(geom,4326)),17,0)
                    ELSE NULL END
            FROM page CROSS JOIN budget ORDER BY id
            """);
        command.CommandTimeout = 3;
        command.Parameters.AddWithValue("take", query.Operation == FeatureOperation.Detail ? 1 : query.Limit + 1);
        command.Parameters.AddWithValue("limit", query.Limit);
        command.Parameters.AddWithValue("vertices", PageVertexBudgetRule.MaximumVertices);
        if (query.Operation == FeatureOperation.Detail)
        {
            command.Parameters.AddWithValue("id", query.FeatureId!.Value);
        }
        else
        {
            var bounds = query.Bounds!.Value;
            command.Parameters.AddWithValue("west", bounds.West);
            command.Parameters.AddWithValue("south", bounds.South);
            command.Parameters.AddWithValue("east", bounds.East);
            command.Parameters.AddWithValue("north", bounds.North);
            command.Parameters.AddWithValue("after", NpgsqlDbType.Uuid, (object?)FeatureCursor.After(query) ?? DBNull.Value);
            command.Parameters.AddWithValue("name", NpgsqlDbType.Text, (object?)query.Name ?? DBNull.Value);
        }
        if (query.Location is { } location)
        {
            command.Parameters.AddWithValue("longitude", location.Longitude);
            command.Parameters.AddWithValue("latitude", location.Latitude);
            command.Parameters.AddWithValue("radius", location.RadiusMeters);
        }
        return command;
    }
}
