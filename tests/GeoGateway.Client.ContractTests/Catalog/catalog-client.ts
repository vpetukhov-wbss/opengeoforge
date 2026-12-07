import createClient from "openapi-fetch";
import type { paths } from "../generated/schema.js";

const client = createClient<paths>({ baseUrl: "http://127.0.0.1:5089", signal: AbortSignal.timeout(10000) });
const list = await client.GET("/api/v1/layers");
if (list.response.status !== 200 || !list.data || list.data.layers.length !== 3) {
    throw new Error("The generated client could not read the public catalogue.");
}

for (const layer of list.data.layers) {
    const detail = await client.GET("/api/v1/layers/{layerId}", { params: { path: { layerId: layer.id } } });
    if (!detail.data || detail.data.id !== layer.id || detail.data.geometryType !== layer.geometryType
        || detail.data.crs !== "OGC:CRS84" || detail.data.dimensions !== 2
        || !detail.data.permissions.discover || detail.data.permissions.edit) {
        throw new Error("The generated detail contract disagrees with catalogue metadata.");
    }
}

const missing = await client.GET("/api/v1/layers/{layerId}", { params: { path: { layerId: "unpublished" } } });
if (missing.response.status !== 404 || missing.error?.type !== "urn:opengeoforge:problem:layer-not-found") {
    throw new Error("The generated client could not consume the documented 404 problem.");
}

const invalid = await client.GET("/api/v1/layers/{layerId}", { params: { path: { layerId: "A".repeat(65) } } });
if (invalid.response.status !== 400 || !invalid.error || !("errors" in invalid.error)
    || invalid.error.errors?.layerId?.length !== 2) {
    throw new Error("The generated client could not consume both validation-rule failures.");
}

console.log("Generated TypeScript client passed: list, three details, typed 400 and 404; no frontend runtime.");
