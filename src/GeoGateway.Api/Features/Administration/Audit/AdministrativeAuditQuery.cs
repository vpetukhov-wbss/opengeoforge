using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace GeoGateway.Api.Features.Administration.Audit;

internal sealed record AdministrativeAuditQuery
{
    [FromQuery(Name = "limit"), Range(1, 100), Description("Page size from 1 to 100. Defaults to 50.")]
    public int? Limit { get; init; }

    [FromQuery(Name = "before"), Description("Exclusive decimal event ID cursor returned by the previous page.")]
    public string? Before { get; init; }
}
