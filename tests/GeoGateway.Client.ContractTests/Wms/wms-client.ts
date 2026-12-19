import createClient from "openapi-fetch";
import type { paths, operations } from "../generated/schema.js";

const client = createClient<paths>({ baseUrl: "http://127.0.0.1:5089", signal: AbortSignal.timeout(10000) });
const query: operations["GetWmsMap"]["parameters"]["query"] = {
    SERVICE: "WMS", REQUEST: "GetMap", VERSION: "1.3.0", LAYERS: "reference-points",
    FORMAT: "image/png", CRS: "EPSG:4326", BBOX: "42.6937,23.3179,42.7017,23.3259", WIDTH: 512, HEIGHT: 512
};
const disabled = await client.GET("/maps/wms", { params: { query }, parseAs: "arrayBuffer" });
if (disabled.response.status !== 503 || disabled.error?.type !== "urn:opengeoforge:problem:wms-unavailable"
    || disabled.response.headers.get("cache-control") !== "no-store") {
    throw new Error("Generated WMS client could not consume the typed disabled-renderer problem.");
}
const invalid = await client.GET("/maps/wms", { params: { query: { ...query, WIDTH: 4096 } }, parseAs: "arrayBuffer" });
if (invalid.response.status !== 400 || !invalid.error || !("errors" in invalid.error)
    || !invalid.error.errors?.query?.length) {
    throw new Error("Generated WMS client could not consume the typed image-budget problem.");
}
console.log("Generated WMS client passed: required query, binary response option and typed no-store 400/503.");
