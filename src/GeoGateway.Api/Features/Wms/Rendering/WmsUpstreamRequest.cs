using System.Globalization;
using GeoGateway.Api.Features.Wms.Requests;
using Microsoft.AspNetCore.WebUtilities;

namespace GeoGateway.Api.Features.Wms.Rendering;

internal static class WmsUpstreamRequest
{
    internal static string Create(WmsMapRequest request)
    {
        var bounds = request.Bounds;
        var bbox = string.Join(',', new[] { bounds.FirstMinimum, bounds.SecondMinimum, bounds.FirstMaximum, bounds.SecondMaximum }
            .Select(value => value.ToString("R", CultureInfo.InvariantCulture)));
        return QueryHelpers.AddQueryString("/geoserver/reference/wms", new Dictionary<string, string?>
        {
            ["SERVICE"] = "WMS",
            ["REQUEST"] = "GetMap",
            ["VERSION"] = request.Version,
            ["LAYERS"] = request.Layer.UpstreamName,
            ["STYLES"] = request.Layer.UpstreamName,
            ["FORMAT"] = "image/png",
            [request.Version == "1.1.1" ? "SRS" : "CRS"] = request.Crs,
            ["BBOX"] = bbox,
            ["WIDTH"] = request.Width.ToString(CultureInfo.InvariantCulture),
            ["HEIGHT"] = request.Height.ToString(CultureInfo.InvariantCulture),
            ["TRANSPARENT"] = request.Transparent ? "TRUE" : "FALSE",
            ["BGCOLOR"] = "0xFFFFFF",
            ["TILED"] = "FALSE",
            ["EXCEPTIONS"] = request.Version == "1.1.1" ? "application/vnd.ogc.se_xml" : "XML"
        });
    }
}
