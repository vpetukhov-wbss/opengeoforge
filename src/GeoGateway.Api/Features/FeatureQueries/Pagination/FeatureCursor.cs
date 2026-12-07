using System.Security.Cryptography;
using System.Text.Json;
using GeoGateway.Api.Features.FeatureQueries.Requests;

namespace GeoGateway.Api.Features.FeatureQueries.Pagination;

internal static class FeatureCursor
{
    // A continuation hint, not a credential. Scope binds all normalized query inputs.
    internal static string Fingerprint(FeatureQuery query) => Convert.ToHexStringLower(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(query with { Cursor = null })));

    internal static string Create(FeatureQuery query, Guid lastId) => $"v1.{Fingerprint(query)}.{lastId:D}";

    internal static Guid? After(FeatureQuery query) => query.Cursor is null ? null : Guid.ParseExact(query.Cursor[68..], "D");
}
