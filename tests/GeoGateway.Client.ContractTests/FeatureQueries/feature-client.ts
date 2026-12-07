import createClient from "openapi-fetch";
import type { paths, components } from "../generated/schema.js";

const client = createClient<paths>({ baseUrl: "http://127.0.0.1:5089", signal: AbortSignal.timeout(10000) });
const invalid = await client.GET("/api/v1/features/{layerId}", {
    params: { path: { layerId: "reference-points" }, query: { bbox: "0,0,180,90" } }
});
if (invalid.response.status !== 400 || !invalid.error || !("errors" in invalid.error)
    || !invalid.error.errors?.query?.length) {
    throw new Error("Generated feature client could not consume the bounded-query validation problem.");
}
const disabled = await client.GET("/api/v1/features/{layerId}", {
    params: { path: { layerId: "reference-points" }, query: { bbox: "23,42,24,43", limit: 1 } }
});
if (disabled.response.status !== 503 || disabled.error?.type !== "urn:opengeoforge:problem:feature-query-unavailable") {
    throw new Error("Generated feature client did not receive the documented disabled-database problem.");
}

// Compiled against generated discriminated geometry contracts, without a frontend dependency.
export function firstLongitude(feature: components["schemas"]["GeoJsonFeature"]): number | undefined {
    const geometry = feature.geometry;
    switch (geometry.type) {
        case "Point": return geometry.coordinates[0];
        case "LineString": return geometry.coordinates[0]?.[0];
        case "Polygon": return geometry.coordinates[0]?.[0]?.[0];
    }
}
console.log("Generated feature client passed: required bbox, typed 400/503 and Point/LineString/Polygon coordinates.");
