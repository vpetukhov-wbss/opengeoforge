namespace GeoGateway.Api.Validation;

internal interface IValidationRule<in T>
{
    string ErrorMessage { get; }

    bool IsSatisfiedBy(T value);
}
