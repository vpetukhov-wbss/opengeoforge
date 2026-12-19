using GeoGateway.Api.Features.Administration.Audit;
using GeoGateway.Api.Features.Administration.Audit.Rules;
using GeoGateway.Api.Validation;
using Xunit;

namespace GeoGateway.Api.Tests.Administration.Audit;

public sealed class AdminAuditValidationTests
{
    private static readonly AdminAuditEvent ValidEvent = new()
    {
        ActorIssuer = "https://identity.example.invalid",
        ActorSubject = "opaque-subject",
        ActionCode = "workspace.created",
        ResourceId = "workspace-a",
        WorkspaceId = "workspace-a",
        Outcome = AdminAuditOutcome.Succeeded,
        CorrelationId = "0HCI:00000001"
    };

    [Fact]
    public void Event_rules_allow_versionable_codes_and_identifiers_and_reject_unbounded_fields()
    {
        var validation = new ValidatingRule<AdminAuditEvent>(new AdminAuditActorRule(), new AdminAuditEventFieldsRule());
        Assert.Empty(validation.Validate(ValidEvent));
        Assert.Empty(validation.Validate(ValidEvent with { WorkspaceId = null, Outcome = AdminAuditOutcome.Failed }));
        foreach (var invalid in new[]
        {
            ValidEvent with { ActorIssuer = "http://identity.example.invalid" },
            ValidEvent with { ActorIssuer = "https://identity.example.invalid?unexpected=value" },
            ValidEvent with { ActorSubject = new string('s', 257) },
            ValidEvent with { ActorSubject = "subject\n" },
            ValidEvent with { WorkspaceId = "workspace--a" },
            ValidEvent with { ResourceId = "unbounded payload" },
            ValidEvent with { ActionCode = "Workspace.Created" },
            ValidEvent with { CorrelationId = new string('c', 129) },
            ValidEvent with { Outcome = (AdminAuditOutcome)99 }
        })
        {
            Assert.Single(validation.Validate(invalid));
        }
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(101, null)]
    [InlineData(10, 0L)]
    [InlineData(10, -1L)]
    public void Page_rules_reject_unbounded_requests_and_nonpositive_cursors(int limit, long? beforeEventId)
    {
        var validation = new ValidatingRule<AdminAuditPageRequest>(new AdminAuditPageRule());
        Assert.Single(validation.Validate(new(limit, beforeEventId)));
    }
}
