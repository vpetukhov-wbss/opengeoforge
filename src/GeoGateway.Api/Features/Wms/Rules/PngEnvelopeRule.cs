using System.Buffers.Binary;
using GeoGateway.Api.Features.Wms.Rendering;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Wms.Rules;

internal sealed class PngEnvelopeRule : IValidationRule<WmsImage>
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    public string ErrorMessage => "The renderer must return a bounded PNG envelope with the requested dimensions.";
    public bool IsSatisfiedBy(WmsImage value)
    {
        var bytes = value.Bytes.AsSpan();
        return bytes.Length >= 45 && bytes.StartsWith(Signature) &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[8..]) == 13 && bytes.Slice(12, 4).SequenceEqual("IHDR"u8) &&
            BinaryPrimitives.ReadUInt32BigEndian(bytes[16..]) == value.Request.Width && BinaryPrimitives.ReadUInt32BigEndian(bytes[20..]) == value.Request.Height &&
            bytes[^12..].SequenceEqual(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 });
    }
}
