using System.Text.Json.Serialization;

namespace OpenGeoForge.Contracts.Administration.Membership.Models;

[JsonConverter(typeof(JsonStringEnumConverter<WorkspaceMemberRole>))]
public enum WorkspaceMemberRole : short
{
    [JsonStringEnumMemberName("member")]
    Member = 1,
    [JsonStringEnumMemberName("administrator")]
    Administrator = 2
}
