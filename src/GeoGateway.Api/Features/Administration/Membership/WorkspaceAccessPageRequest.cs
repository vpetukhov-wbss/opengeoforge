using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Membership;

internal sealed record WorkspaceAccessPageRequest
{
    internal const int MaximumLimit = 100;

    [FromQuery(Name = "limit"), Range(1, MaximumLimit), Description("Page size from 1 to 100. Defaults to 50.")]
    public int? Limit { get; init; }

    [FromQuery(Name = "after"), Description("Exclusive member ID from the previous page's nextCursor.")]
    public Guid? After { get; init; }

    internal int Size => Limit ?? 50;
}
