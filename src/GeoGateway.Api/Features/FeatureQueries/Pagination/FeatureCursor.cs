using System.Security.Cryptography;
using System.Text.Json;
using GeoGateway.Api.Features.FeatureQueries.Requests;

namespace GeoGateway.Api.Features.FeatureQueries.Pagination;

internal static class FeatureCursor
{
    // A continuation hint, not a credential. Scope binds all normalized query inputs.
    private static string Scope(FeatureQuery query) => Convert.ToHexStringLower(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(query with { Cursor = null })));

    internal static string Create(FeatureQuery query, Guid lastId) => $"v1.{Scope(query)}.{lastId:D}";

    internal static bool Matches(FeatureQuery query) => query.Cursor is null ||
        (query.Cursor.Length == 104 && query.Cursor.StartsWith($"v1.{Scope(query)}.", StringComparison.Ordinal) &&
         Guid.TryParseExact(query.Cursor[68..], "D", out _));

    internal static Guid? After(FeatureQuery query) => query.Cursor is null ? null : Guid.ParseExact(query.Cursor[68..], "D");
}
