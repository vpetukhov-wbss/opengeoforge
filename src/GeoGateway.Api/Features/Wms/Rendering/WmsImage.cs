using GeoGateway.Api.Features.Wms.Requests;

namespace GeoGateway.Api.Features.Wms.Rendering;

internal sealed record WmsImage(byte[] Bytes, WmsMapRequest Request);
