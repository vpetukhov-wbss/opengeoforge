import createClient from "openapi-fetch";
import type { paths } from "../generated/schema.js";

// Compile-only negative contract tests. This function is deliberately never executed.
export function rejectUndocumentedRequests(): void {
    const client = createClient<paths>();
    // @ts-expect-error The public contract has no catalogue write operation.
    void client.POST("/api/v1/layers");
    // @ts-expect-error The generated detail operation requires its path parameter.
    void client.GET("/api/v1/layers/{layerId}");
    // @ts-expect-error Arbitrary CQL/query parameters are absent from this contract.
    void client.GET("/api/v1/layers", { params: { query: { cql_filter: "INCLUDE" } } });
}
