using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Audit.Rules;

internal sealed class AdminAuditActorRule : IValidationRule<AdminAuditEvent>
{
    public string ErrorMessage => "An audit event requires a bounded HTTPS issuer and a non-blank actor subject.";

    public bool IsSatisfiedBy(AdminAuditEvent value) => IsValid(value.ActorIssuer, value.ActorSubject);

    internal static bool IsValid(string? issuer, string? subject) =>
        issuer is { Length: >= 1 and <= 1024 }
        && !issuer.Any(char.IsWhiteSpace)
        && !issuer.Any(char.IsControl)
        && !issuer.Contains('@')
        && !issuer.Contains('?')
        && !issuer.Contains('#')
        && Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri)
        && issuerUri.Scheme == Uri.UriSchemeHttps
        && issuerUri.IsWellFormedOriginalString()
        && subject is { Length: >= 1 and <= 256 }
        && !string.IsNullOrWhiteSpace(subject)
        && !subject.Any(char.IsControl);
}
