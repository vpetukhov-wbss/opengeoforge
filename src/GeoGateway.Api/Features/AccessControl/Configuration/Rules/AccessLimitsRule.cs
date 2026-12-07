using GeoGateway.Api.Validation;

namespace GeoGateway.Api.Features.AccessControl.Configuration.Rules;

internal sealed class AccessLimitsRule : IValidationRule<AccessLimitsOptions>
{
    public string ErrorMessage => "AccessLimits requires bounded positive rate/concurrency/time budgets: caller rate <= 10000/min, global rate <= 100000/min, requests <= 256, queries <= 8, caller queries <= global queries, timeout 1–30 seconds.";

    public bool IsSatisfiedBy(AccessLimitsOptions value) => value.RequestsPerMinute is >= 1 and <= 10000 &&
        value.GlobalRequestsPerMinute is >= 1 and <= 100000 && value.ConcurrentRequests is >= 1 and <= 256 &&
        value.ConcurrentQueries is >= 1 and <= 8 && value.ConcurrentQueries <= value.ConcurrentRequests &&
        value.ConcurrentQueriesPerCaller >= 1 && value.ConcurrentQueriesPerCaller <= value.ConcurrentQueries &&
        value.RequestTimeoutSeconds is >= 1 and <= 30;
}
