import createClient from "openapi-fetch";
import type { paths, operations } from "../generated/schema.js";

// Compile-only checks; actual PNG transport and pixels are exercised in the backend/stack gates.
export function rejectUndocumentedMapRequests(): void {
    const client = createClient<paths>();
    // @ts-expect-error The public map profile is GET only.
    void client.POST("/maps/wms");
    // @ts-expect-error A map request requires its layer, bbox, image dimensions and protocol fields.
    void client.GET("/maps/wms", { params: { query: { SERVICE: "WMS" } } });
    // @ts-expect-error The public profile has no arbitrary renderer URL parameter.
    const upstream: keyof NonNullable<operations["GetWmsMap"]["parameters"]["query"]> = "url";
    void upstream;
}
