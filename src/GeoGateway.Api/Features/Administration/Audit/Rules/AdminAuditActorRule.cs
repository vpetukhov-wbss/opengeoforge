using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Audit.Rules;

internal sealed class AdminAuditActorRule : IValidationRule<AdminAuditEvent>
{
    public string ErrorMessage => "An audit event requires a bounded HTTPS issuer and a non-blank actor subject.";

    public bool IsSatisfiedBy(AdminAuditEvent value) =>
        value.ActorIssuer is { Length: >= 1 and <= 1024 }
        && !value.ActorIssuer.Any(char.IsWhiteSpace)
        && !value.ActorIssuer.Any(char.IsControl)
        && !value.ActorIssuer.Contains('@')
        && !value.ActorIssuer.Contains('?')
        && !value.ActorIssuer.Contains('#')
        && Uri.TryCreate(value.ActorIssuer, UriKind.Absolute, out var issuer)
        && issuer.Scheme == Uri.UriSchemeHttps
        && issuer.IsWellFormedOriginalString()
        && value.ActorSubject is { Length: >= 1 and <= 256 }
        && !string.IsNullOrWhiteSpace(value.ActorSubject)
        && !value.ActorSubject.Any(char.IsControl);
}
