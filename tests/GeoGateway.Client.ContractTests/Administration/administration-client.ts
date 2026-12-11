import createClient from "openapi-fetch";
import type { paths } from "../generated/schema.js";

const client = createClient<paths>({ baseUrl: "http://127.0.0.1:5089", signal: AbortSignal.timeout(10000) });
const result = await client.GET("/api/v1/admin/context");
if (result.response.status !== 401 || result.data !== undefined
    || result.response.headers.get("www-authenticate") !== "Bearer"
    || result.error?.type !== "urn:opengeoforge:problem:authentication-required" || !result.error.traceId) {
    throw new Error("The generated client could not consume the administrative access challenge.");
}

console.log("Generated administration client passed the typed bearer challenge.");
