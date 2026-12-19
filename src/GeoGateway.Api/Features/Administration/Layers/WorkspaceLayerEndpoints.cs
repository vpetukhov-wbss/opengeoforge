using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.Administration.Layers.Data;
using GeoGateway.Api.Features.Administration.Layers.Rules;
using GeoGateway.Api.Features.Administration.Membership;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Workspaces.Rules;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Layers.Models;
using OpenGeoForge.Contracts.Administration.Layers.Requests;
using OpenGeoForge.Contracts.Administration.Layers.Responses;

namespace GeoGateway.Api.Features.Administration.Layers;

internal static class WorkspaceLayerEndpoints
{
    private const string ReadPolicy = "WorkspaceLayerAdminRead";
    private const string RegisterPolicy = "WorkspaceLayerRegister";
    private const string EditPolicy = "WorkspaceLayerAdminEdit";
    private const string ReadPublishedPolicy = "WorkspaceLayerPublishedRead";

    private static readonly ValidatingRule<WorkspaceLayerPageRequest> PageValidation = new(new WorkspaceLayerPageRule());
    private static readonly ValidatingRule<string> LayerIds = new(new LayerIdLengthRule(), new LayerIdFormatRule());
    private static readonly ValidatingRule<string> RegistrationIds =
        new(new LayerIdLengthRule(), new LayerIdFormatRule(), new WorkspaceLayerRegistrationIdRule());
    private static readonly ValidatingRule<WorkspaceLayerProfile> ProfileValidation =
        new(new WorkspaceLayerGeometryRule(), new WorkspaceLayerBoundsRule(), new WorkspaceLayerAttributionRule());
    private static readonly ValidatingRule<WorkspaceLayerSettings> SettingsValidation =
        new(new WorkspaceLayerTextRule(), new WorkspaceLayerPresentationRule());
    private static readonly ValidatingRule<Guid> VersionValidation = new(new WorkspaceVersionRule());

    internal static void AddWorkspaceLayers(this IServiceCollection services)
    {
        services.AddSingleton<WorkspaceLayerStore>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => RequireActor(policy, actor =>
                actor.CanReadWorkspace && ScopeAllows(actor, LayerOperation.Discover)))
            .AddPolicy(RegisterPolicy, policy => RequireActor(policy, actor => actor.CanWritePlatform && actor.CanDelegatePlatform))
            .AddPolicy(EditPolicy, policy => RequireActor(policy, actor =>
                actor.CanWriteWorkspace && ScopeAllows(actor, LayerOperation.Edit)))
            .AddPolicy(ReadPublishedPolicy, policy => RequireActor(policy, actor => ScopeAllows(actor, LayerOperation.Discover)));
    }

    internal static void MapWorkspaceLayers(this RouteGroupBuilder group)
    {
        var layers = group.MapGroup("/workspaces/{workspaceId}/layers");
        layers.MapGet("", ListAsync)
            .WithName("ListWorkspaceLayers").WithSummary("List layers visible to the Workspace Administrator")
            .WithDescription("Requires an active Workspace Administrator with workspace read and exact discovery authority per layer.")
            .Produces<WorkspaceLayerListResponse>().DescribeRequest(ReadPolicy);
        layers.MapGet("/{layerId}", GetAsync)
            .WithName("GetWorkspaceLayer").WithSummary("Read one workspace layer's settings and version")
            .Produces<WorkspaceLayerResponse>().DescribeRequest(ReadPolicy);
        layers.MapPost("", RegisterAsync)
            .WithName("RegisterWorkspaceLayer").WithSummary("Register a draft layer profile and initial settings")
            .WithDescription("Requires platform write and delegation. Registration assigns no layer grants.")
            .Produces<WorkspaceLayerResponse>(StatusCodes.Status201Created).DescribeWrite(RegisterPolicy);
        layers.MapPut("/{layerId}", UpdateAsync)
            .WithName("UpdateWorkspaceLayer").WithSummary("Replace display and presentation settings")
            .WithDescription("Requires workspace write, exact edit authority on the layer and its current version.")
            .Produces<WorkspaceLayerResponse>().DescribeWrite(EditPolicy);
        layers.MapPost("/{layerId}/publish", PublishAsync)
            .WithName("PublishWorkspaceLayer").WithSummary("Publish the layer's catalogue metadata")
            .WithDescription("Makes the metadata discoverable to granted workspace members. Requires the current version and exact edit authority.")
            .Produces<WorkspaceLayerResponse>().DescribeWrite(EditPolicy);
        layers.MapPost("/{layerId}/withdraw", WithdrawAsync)
            .WithName("WithdrawWorkspaceLayer").WithSummary("Withdraw the layer's catalogue metadata")
            .WithDescription("Returns the catalogue entry to draft. Requires the current version and exact edit authority.")
            .Produces<WorkspaceLayerResponse>().DescribeWrite(EditPolicy);
    }

    internal static void MapPublishedWorkspaceLayers(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/v1/workspaces/{workspaceId}/layers", ListPublishedAsync)
            .WithGroupName("v1").WithTags("Layers").WithName("ListPublishedWorkspaceLayers")
            .WithSummary("List published catalogue entries for a workspace")
            .WithDescription("Requires the discovery scope, active membership and an exact discover grant per layer. Sorted by layer ID. No-store.")
            .Produces<WorkspacePublishedLayerPage>().DescribeRequest(ReadPublishedPolicy);

    private static void RequireActor(AuthorizationPolicyBuilder policy, Func<WorkspaceMembershipActor, bool> allows) => policy
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser()
        .RequireAssertion(context => context.Resource is HttpContext http && WorkspaceMembershipAuthority.Resolve(http) is { } actor && allows(actor));

    private static RouteHandlerBuilder DescribeRequest(this RouteHandlerBuilder endpoint, string policy) => endpoint
        .RequireAuthorization(policy).DescribeAdministrativeAccess()
        .ProducesValidationProblem().ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static RouteHandlerBuilder DescribeWrite(this RouteHandlerBuilder endpoint, string policy) => endpoint
        .DescribeRequest(policy).WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
        .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

    private static Task<IResult> ListAsync(Guid workspaceId, [AsParameters] WorkspaceLayerPageRequest page,
        HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = PageValidation.Validate(page);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "page", failures);
            }
            var layers = await store.ListAsync(workspaceId, page, actor, cancellationToken);
            return layers is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(layers);
        });

    private static Task<IResult> ListPublishedAsync(Guid workspaceId, [AsParameters] WorkspaceLayerPageRequest page,
        HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = PageValidation.Validate(page);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "page", failures);
            }
            var layers = await store.ListPublishedAsync(workspaceId, page, actor, cancellationToken);
            return layers is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(layers);
        });

    private static Task<IResult> GetAsync(Guid workspaceId, string layerId, HttpContext context,
        WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = LayerIds.Validate(layerId);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "layerId", failures);
            }
            var layer = await store.GetAsync(workspaceId, layerId, actor, cancellationToken);
            return layer is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(layer);
        });

    private static Task<IResult> RegisterAsync(Guid workspaceId, RegisterWorkspaceLayerRequest request, HttpContext context,
        WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = RegistrationIds.Validate(request.LayerId);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "layerId", failures);
            }
            failures = request.Profile is null ? ["A layer profile is required."] : ProfileValidation.Validate(request.Profile);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "profile", failures);
            }
            failures = ValidateSettings(request.Settings);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "settings", failures);
            }
            var result = await store.RegisterAsync(workspaceId, request, actor, cancellationToken);
            return result.Layer is { } layer ? TypedResults.Json(layer, statusCode: StatusCodes.Status201Created) :
                WorkspaceLayerProblems.Mutation(context, result.Status);
        });

    private static Task<IResult> UpdateAsync(Guid workspaceId, string layerId, UpdateWorkspaceLayerRequest request,
        HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = ValidateTarget(layerId, request.Version);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "layer", failures);
            }
            failures = ValidateSettings(request.Settings);
            if (failures.Count != 0)
            {
                return WorkspaceLayerProblems.Invalid(context, "settings", failures);
            }
            return Updated(context, await store.UpdateAsync(workspaceId, layerId, request, actor, cancellationToken));
        });

    private static Task<IResult> PublishAsync(Guid workspaceId, string layerId, ChangeWorkspaceLayerPublicationRequest request,
        HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        SetPublicationAsync(new(workspaceId, layerId), request, WorkspaceLayerPublicationState.Published, context, store, cancellationToken);

    private static Task<IResult> WithdrawAsync(Guid workspaceId, string layerId, ChangeWorkspaceLayerPublicationRequest request,
        HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        SetPublicationAsync(new(workspaceId, layerId), request, WorkspaceLayerPublicationState.Draft, context, store, cancellationToken);

    private static Task<IResult> SetPublicationAsync(WorkspaceLayerTarget target, ChangeWorkspaceLayerPublicationRequest request,
        WorkspaceLayerPublicationState state, HttpContext context, WorkspaceLayerStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = ValidateTarget(target.LayerId, request.Version);
            return failures.Count == 0
                ? Updated(context, await store.SetPublicationAsync(target, request.Version, state, actor, cancellationToken))
                : WorkspaceLayerProblems.Invalid(context, "layer", failures);
        });

    private static IReadOnlyList<string> ValidateTarget(string layerId, Guid version) =>
        [.. LayerIds.Validate(layerId), .. VersionValidation.Validate(version)];

    private static IReadOnlyList<string> ValidateSettings(WorkspaceLayerSettings? settings) =>
        settings is null ? ["Layer settings are required."] : SettingsValidation.Validate(settings);

    private static IResult Updated(HttpContext context, WorkspaceLayerMutation result) =>
        result.Layer is { } layer ? TypedResults.Ok(layer) : WorkspaceLayerProblems.Mutation(context, result.Status);

    private static bool ScopeAllows(WorkspaceMembershipActor actor, LayerOperation operation) =>
        (actor.OperationMask & (1 << (int)operation)) != 0;

    private static async Task<IResult> ExecuteAsync(HttpContext context, WorkspaceLayerStore store,
        Func<WorkspaceMembershipActor, Task<IResult>> operation)
    {
        if (WorkspaceMembershipAuthority.Resolve(context) is not { } actor)
        {
            return WorkspaceMembershipProblems.Denied();
        }
        if (!store.Enabled)
        {
            return WorkspaceLayerProblems.Storage(context);
        }
        try
        {
            return await operation(actor);
        }
        catch (NpgsqlException error) when (!context.RequestAborted.IsCancellationRequested)
        {
            return WorkspaceLayerProblems.Storage(context, error);
        }
    }
}
