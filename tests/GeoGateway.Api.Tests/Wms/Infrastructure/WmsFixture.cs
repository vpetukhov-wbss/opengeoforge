using System.Net;
using System.Net.Http.Headers;
using System.Web;

namespace GeoGateway.Api.Tests.Wms.Infrastructure;

internal static class WmsFixture
{
    // Public synthetic 1x1 PNG fixture. Actual geospatial rendering is verified in private-stack CI.
    internal static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9Zl1sAAAAASUVORK5CYII=");
    internal const string Path = "/maps/wms?SERVICE=WMS&REQUEST=GetMap&VERSION=1.3.0&LAYERS=reference-points&STYLES=&FORMAT=image%2Fpng&CRS=EPSG%3A4326&BBOX=42.69%2C23.31%2C42.71%2C23.33&WIDTH=1&HEIGHT=1";

    internal static string Change(string key, string value)
    {
        var query = HttpUtility.ParseQueryString(Path[(Path.IndexOf('?') + 1)..]);
        query[key] = value;
        return "/maps/wms?" + query;
    }

    internal static HttpResponseMessage Image()
    {
        var result = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Png) };
        result.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        return result;
    }
}
