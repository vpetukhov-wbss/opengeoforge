import createClient from "openapi-fetch";
import type { paths, components, operations } from "../generated/schema.js";

// Negative compilation checks are deliberately never executed.
export function rejectUndocumentedFeatureRequests(): void {
    const client = createClient<paths>();
    // @ts-expect-error Bbox is mandatory for collection requests.
    void client.GET("/api/v1/features/{layerId}", { params: { path: { layerId: "reference-points" } } });
    // @ts-expect-error Identify also requires location and metric radius.
    void client.GET("/api/v1/identify/{layerId}", { params: { path: { layerId: "reference-points" }, query: { bbox: "23,42,24,43" } } });
    // openapi-fetch's generic call accepts structural subtypes; check the generated parameter type itself.
    // @ts-expect-error Raw CQL is absent from the generated query contract.
    const filter: operations["ListFeatures"]["parameters"]["query"] = { bbox: "23,42,24,43", cql_filter: "INCLUDE" };
    void filter;
    // @ts-expect-error GeometryCollection/multipart are not published by these single-geometry reference tables.
    const geometry: components["schemas"]["GeoJsonGeometry"] = { type: "MultiPoint", coordinates: [[23, 42]] };
    void geometry;
    // @ts-expect-error Polygon coordinates have three numeric array levels.
    const polygon: components["schemas"]["GeoJsonGeometry"] = { type: "Polygon", coordinates: [[23, 42]] };
    void polygon;
}
