using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Membership;

internal sealed record WorkspaceGrantPath
{
    [FromRoute(Name = "workspaceId")]
    public Guid WorkspaceId { get; init; }

    [FromRoute(Name = "layerId")]
    public required string LayerId { get; init; }

    [FromRoute(Name = "memberId")]
    public Guid MemberId { get; init; }

    [FromRoute(Name = "operation"), Description("One exact operation: discover, query, render or edit.")]
    public required string Operation { get; init; }
}
