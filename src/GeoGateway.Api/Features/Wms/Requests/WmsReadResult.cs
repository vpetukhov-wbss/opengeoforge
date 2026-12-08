namespace GeoGateway.Api.Features.Wms.Requests;

internal sealed record WmsReadResult(WmsMapRequest? Request, IReadOnlyList<string> Failures);
