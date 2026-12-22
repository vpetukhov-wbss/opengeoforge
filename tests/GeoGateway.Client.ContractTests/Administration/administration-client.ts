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

const platformServices = await client.GET("/api/v1/admin/services");
const platformLimits = await client.GET("/api/v1/admin/limits");
for (const result of [platformServices, platformLimits]) {
    if (result.response.status !== 401 || result.error?.type !== "urn:opengeoforge:problem:authentication-required") {
        throw new Error("The generated platform operations client did not receive a typed bearer challenge.");
    }
}

const directory = await client.GET("/api/v1/admin/workspaces", { params: { query: { limit: 1 } } });
const create = await client.POST("/api/v1/admin/workspaces", { body: { slug: "demo", displayName: "Demo" } });
for (const result of [directory, create]) {
    if (result.response.status !== 401 || result.data !== undefined
        || result.error?.type !== "urn:opengeoforge:problem:authentication-required") {
        throw new Error("The generated workspace directory client did not receive a typed bearer challenge.");
    }
}

const workspaceId = "8fdb8457-d8bd-495f-80d5-35ca3a85e3ba";
const memberId = "43bfba8f-ffde-45f0-a575-f799bcea87ed";
const member = await client.POST("/api/v1/admin/workspaces/{workspaceId}/members", {
    params: { path: { workspaceId } },
    body: { issuer: "https://issuer.example.invalid", subject: "synthetic-member", role: "administrator" },
});
const grant = await client.PUT("/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants/{memberId}/{operation}", {
    params: { path: { workspaceId, layerId: "workspace-layer", memberId, operation: "discover" } },
});
const effective = await client.GET("/api/v1/workspace-layers/{layerId}/permissions", {
    params: { path: { layerId: "workspace-layer" } },
});
for (const result of [member, grant, effective]) {
    if (result.response.status !== 401 || result.error?.type !== "urn:opengeoforge:problem:authentication-required") {
        throw new Error("The generated workspace membership client did not receive a typed bearer challenge.");
    }
}

const registerLayer = await client.POST("/api/v1/admin/workspaces/{workspaceId}/layers", {
    params: { path: { workspaceId } },
    body: {
        layerId: "demo-layer",
        profile: {
            geometryType: "Point", sourceCrs: "EPSG:4326",
            bounds: { west: 23, south: 42, east: 23, north: 42 },
            attribution: { license: "CC0-1.0", source: "https://data.example.invalid/catalogue" },
        },
        settings: { title: "Demo", description: "", color: "#2277AA", opacity: 1 },
    },
});
const publishLayer = await client.POST("/api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/publish", {
    params: { path: { workspaceId, layerId: "demo-layer" } },
    body: { version: memberId },
});
const workspaceCatalogue = await client.GET("/api/v1/workspaces/{workspaceId}/layers", {
    params: { path: { workspaceId }, query: { limit: 1 } },
});
for (const result of [registerLayer, publishLayer, workspaceCatalogue]) {
    if (result.response.status !== 401 || result.error?.type !== "urn:opengeoforge:problem:authentication-required") {
        throw new Error("The generated workspace layer client did not receive a typed bearer challenge.");
    }
}
