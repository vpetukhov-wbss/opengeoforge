using System.Security.Claims;
using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Authentication.Rules;

internal sealed class SubjectClaimRule : IValidationRule<ClaimsPrincipal>
{
    public string ErrorMessage => "The access token requires one bounded non-whitespace subject.";

    public bool IsSatisfiedBy(ClaimsPrincipal value)
    {
        var subjects = value.FindAll("sub").ToArray();
        return subjects.Length == 1 && subjects[0].Value.Length is >= 1 and <= 256 &&
            !string.IsNullOrWhiteSpace(subjects[0].Value) && !subjects[0].Value.Any(char.IsControl);
    }
}
