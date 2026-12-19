using GeoGateway.Api.Features.Administration.Rules;
using GeoGateway.Api.Validation;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;

namespace GeoGateway.Api.Features.Administration.Workspaces.Rules;

internal sealed class WorkspaceSlugRule : IValidationRule<WorkspaceMetadata>
{
    private static readonly WorkspaceIdRule SlugFormat = new();

    public string ErrorMessage => "The slug must contain 1 to 64 lowercase ASCII letters or digits with single separating hyphens.";

    public bool IsSatisfiedBy(WorkspaceMetadata value) => SlugFormat.IsSatisfiedBy(value.Slug);
}
