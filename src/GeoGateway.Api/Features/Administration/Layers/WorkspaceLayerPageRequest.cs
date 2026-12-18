using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Layers;

internal sealed record WorkspaceLayerPageRequest
{
    internal const int MaximumLimit = 100;

    [FromQuery(Name = "limit"), Range(1, MaximumLimit), Description("Page size from 1 to 100. Defaults to 50.")]
    public int? Limit { get; init; }

    [FromQuery(Name = "after"), MaxLength(64), Description("Exclusive layer ID from the previous page's nextCursor.")]
    public string? After { get; init; }

    internal int Size => Limit ?? 50;
}
