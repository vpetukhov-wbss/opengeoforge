using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace OpenGeoForge.Contracts.Administration.Layers.Requests;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegisterWorkspaceLayerRequest
{
    [MinLength(1), MaxLength(64), RegularExpression("^[a-z][a-z0-9]*(?:-[a-z0-9]+)*$")]
    public required string LayerId { get; init; }

    public required WorkspaceLayerProfile Profile { get; init; }
    public required WorkspaceLayerSettings Settings { get; init; }
}
