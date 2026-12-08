using GeoGateway.Api.Features.Wms.Requests;
using GeoGateway.Api.Features.Wms.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rendering;

internal sealed class WmsRenderer(HttpClient client)
{
    internal const int MaximumResponseBytes = 4 * 1024 * 1024;
    private static readonly ValidatingRule<WmsImage> ImageValidation = new(new PngEnvelopeRule());
    private static readonly ValidatingRule<HttpResponseMessage> HeadersValidation = new(new WmsResponseHeadersRule());

    internal async Task<byte[]> RenderAsync(WmsMapRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, WmsUpstreamRequest.Create(request));
        message.Headers.Accept.ParseAdd("image/png");
        using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (HeadersValidation.Validate(response).Count != 0) throw new WmsUpstreamException();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, MaximumResponseBytes + 1 - (int)output.Length)), cancellationToken);
            if (read == 0) break;
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            if (output.Length > MaximumResponseBytes) throw new WmsUpstreamException();
        }
        var bytes = output.ToArray();
        if (ImageValidation.Validate(new(bytes, request)).Count != 0) throw new WmsUpstreamException();
        return bytes;
    }
}
