using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Audit.Rules;

internal sealed class AdminAuditPageRule : IValidationRule<AdminAuditPageRequest>
{
    public string ErrorMessage => "An audit page requires a limit of 1 to 100 and an optional positive event ID cursor.";

    public bool IsSatisfiedBy(AdminAuditPageRequest value) =>
        value.Limit is >= 1 and <= 100 && value.BeforeEventId is null or > 0;
}
