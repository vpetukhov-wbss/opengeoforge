using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Operations.Models;

[JsonConverter(typeof(JsonStringEnumConverter<PlatformServiceState>))]
public enum PlatformServiceState
{
    [JsonStringEnumMemberName("unknown")]
    Unknown = 0,
    [JsonStringEnumMemberName("healthy")]
    Healthy = 1,
    [JsonStringEnumMemberName("unhealthy")]
    Unhealthy = 2,
    [JsonStringEnumMemberName("stale")]
    Stale = 3,
    [JsonStringEnumMemberName("not-configured")]
    NotConfigured = 4
}
