using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Layers.Models;

namespace GeoGateway.Api.Features.Administration.Layers.Rules;

internal sealed class WorkspaceLayerAttributionRule : IValidationRule<WorkspaceLayerProfile>
{
    public string ErrorMessage => "Attribution requires a non-blank license and an HTTPS source URL without credentials, query or fragment.";

    public bool IsSatisfiedBy(WorkspaceLayerProfile value) =>
        value.Attribution is { License: { Length: >= 1 and <= 64 } license, Source: { Length: >= 1 and <= 512 } source } &&
        !string.IsNullOrWhiteSpace(license) && !license.Any(char.IsControl) &&
        !source.Any(char.IsControl) && Uri.TryCreate(source, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0 && !source.Contains('?') && !source.Contains('#') &&
        uri.IsWellFormedOriginalString();
}
