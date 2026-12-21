using System.Globalization;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.Administration.Audit.Rules;

internal sealed class AdministrativeAuditQueryRule : IValidationRule<AdministrativeAuditQuery>
{
    public string ErrorMessage => "Use limit 1 to 100 and an optional positive decimal audit cursor.";

    public bool IsSatisfiedBy(AdministrativeAuditQuery value) => value.Limit is null or >= 1 and <= 100 &&
        (value.Before is null || value.Before.Length is >= 1 and <= 19 &&
         long.TryParse(value.Before, NumberStyles.None, CultureInfo.InvariantCulture, out var cursor) && cursor > 0);
}
