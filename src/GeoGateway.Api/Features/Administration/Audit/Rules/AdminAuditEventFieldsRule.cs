using System.Text.RegularExpressions;
using GeoGateway.Api.Features.Administration.Rules;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Audit.Rules;

internal sealed partial class AdminAuditEventFieldsRule : IValidationRule<AdminAuditEvent>
{
    private static readonly WorkspaceIdRule WorkspaceIds = new();
    public string ErrorMessage => "An audit event requires a known outcome, an action code and bounded identifiers.";

    public bool IsSatisfiedBy(AdminAuditEvent value) =>
        Enum.IsDefined(value.Outcome)
        && value.ActionCode is { Length: <= 64 } && ActionPattern().IsMatch(value.ActionCode)
        && value.ResourceId is { Length: <= 128 } && ResourcePattern().IsMatch(value.ResourceId)
        && value.CorrelationId is { Length: <= 128 } && CorrelationPattern().IsMatch(value.CorrelationId)
        && (value.WorkspaceId is null || WorkspaceIds.IsSatisfiedBy(value.WorkspaceId));

    [GeneratedRegex(@"\A[a-z][a-z0-9]*(?:\.[a-z][a-z0-9]*)+\z", RegexOptions.CultureInvariant)]
    private static partial Regex ActionPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9_-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ResourcePattern();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9:_-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex CorrelationPattern();
}
