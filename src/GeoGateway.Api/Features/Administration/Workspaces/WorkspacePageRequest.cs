using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Workspaces;

internal sealed record WorkspacePageRequest
{
    internal const int MaximumLimit = 100;

    [FromQuery(Name = "limit"), Range(1, MaximumLimit), Description("Page size from 1 to 100. Defaults to 50.")]
    public int? Limit { get; init; }

    [FromQuery(Name = "after"), Description("Exclusive workspace ID cursor returned by the preceding page.")]
    public Guid? After { get; init; }

    internal int Size => Limit ?? 50;
}
