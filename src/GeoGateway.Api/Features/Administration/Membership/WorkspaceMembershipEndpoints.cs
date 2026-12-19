using GeoGateway.Api.Features.AccessControl.Authorization;
using GeoGateway.Api.Features.AccessControl.Configuration;
using GeoGateway.Api.Features.Administration.Membership.Data;
using GeoGateway.Api.Features.Administration.Membership.Rules;
using GeoGateway.Api.Features.Catalog.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Membership.Models;
using OpenGeoForge.Contracts.Administration.Membership.Requests;
using OpenGeoForge.Contracts.Administration.Membership.Responses;

namespace GeoGateway.Api.Features.Administration.Membership;

internal static class WorkspaceMembershipEndpoints
{
    private const string ReadPolicy = "WorkspaceMembershipRead";
    private const string WritePolicy = "WorkspaceMembershipWrite";
    private static readonly ValidatingRule<WorkspaceAccessPageRequest> PageValidation = new(new WorkspaceAccessPageRule());
    private static readonly ValidatingRule<CreateWorkspaceMemberRequest> MemberValidation =
        new(new WorkspaceMemberIdentityRule(), new WorkspaceMemberRoleRule());
    private static readonly ValidatingRule<string> LayerValidation = new(new LayerIdLengthRule(), new LayerIdFormatRule());

    internal static void AddWorkspaceMembership(this IServiceCollection services)
    {
        services.AddSingleton<WorkspaceMembershipStore>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ReadPolicy, policy => RequireActor(policy, write: false))
            .AddPolicy(WritePolicy, policy => RequireActor(policy, write: true));
    }

    internal static void MapWorkspaceMembership(this RouteGroupBuilder group)
    {
        var workspace = group.MapGroup("/workspaces/{workspaceId}");
        workspace.MapGet("/members", ListMembersAsync)
            .WithName("ListWorkspaceMembers").WithSummary("List members in one workspace")
            .WithDescription("Requires platform read or delegation, or active workspace administration with the workspace read scope.")
            .Produces<WorkspaceMemberPage>().DescribeMembershipRequest(ReadPolicy);
        workspace.MapPost("/members", AddMemberAsync)
            .WithName("AddWorkspaceMember").WithSummary("Add a workspace member or administrator")
            .WithDescription("Platform delegates assign both roles. Active Workspace Admins with workspace write may add ordinary members.")
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .Produces<WorkspaceMember>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge).ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .DescribeMembershipWrite();
        workspace.MapDelete("/members/{memberId}", RevokeMemberAsync)
            .WithName("RevokeWorkspaceMember").WithSummary("Revoke membership and its layer grants")
            .Produces(StatusCodes.Status204NoContent).DescribeMembershipWrite();
        workspace.MapGet("/layers/{layerId}/grants", ListGrantsAsync)
            .WithName("ListWorkspaceLayerGrants").WithSummary("List the stored grants for one workspace layer")
            .Produces<WorkspaceLayerGrantPage>().DescribeMembershipRequest(ReadPolicy);
        workspace.MapPut("/layers/{layerId}/grants/{memberId}/{operation}", GrantAsync)
            .WithName("GrantWorkspaceLayerOperation").WithSummary("Grant one exact workspace layer operation")
            .WithDescription("Requires authority to delegate this operation within the workspace. Repeated grants return 204.")
            .Produces(StatusCodes.Status204NoContent).DescribeMembershipWrite();
        workspace.MapDelete("/layers/{layerId}/grants/{memberId}/{operation}", RevokeGrantAsync)
            .WithName("RevokeWorkspaceLayerOperation").WithSummary("Revoke one exact workspace layer operation")
            .WithDescription("Requires authority to delegate this operation within the workspace. Repeated revocations return 204.")
            .Produces(StatusCodes.Status204NoContent).DescribeMembershipWrite();
    }

    private static void RequireActor(AuthorizationPolicyBuilder policy, bool write) => policy
        .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser()
        .RequireAssertion(context =>
        {
            if (context.Resource is not HttpContext http || ResolveActor(http) is not { } actor)
            {
                return false;
            }
            return actor.CanDelegatePlatform || (write ? actor.CanWriteWorkspace : actor.CanReadPlatform || actor.CanReadWorkspace);
        });

    private static RouteHandlerBuilder DescribeMembershipRequest(this RouteHandlerBuilder endpoint, string policy) => endpoint
        .RequireAuthorization(policy).DescribeAdministrativeAccess()
        .ProducesValidationProblem().ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static RouteHandlerBuilder DescribeMembershipWrite(this RouteHandlerBuilder endpoint) => endpoint
        .DescribeMembershipRequest(WritePolicy)
        .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    private static Task<IResult> ListMembersAsync(Guid workspaceId, [AsParameters] WorkspaceAccessPageRequest page,
        HttpContext context, WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = PageValidation.Validate(page);
            if (failures.Count != 0)
            {
                return WorkspaceMembershipProblems.Invalid(context, "limit", failures);
            }
            var members = await store.ListMembersAsync(workspaceId, page, actor, cancellationToken);
            return members is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(members);
        });

    private static Task<IResult> ListGrantsAsync(Guid workspaceId, string layerId, [AsParameters] WorkspaceAccessPageRequest page,
        HttpContext context, WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = PageValidation.Validate(page);
            if (failures.Count != 0)
            {
                return WorkspaceMembershipProblems.Invalid(context, "limit", failures);
            }
            failures = LayerValidation.Validate(layerId);
            if (failures.Count != 0)
            {
                return WorkspaceMembershipProblems.Invalid(context, "layerId", failures);
            }
            var grants = await store.ListLayerGrantsAsync(workspaceId, layerId, page, actor, cancellationToken);
            return grants is null ? WorkspaceMembershipProblems.Denied() : TypedResults.Ok(grants);
        });

    private static Task<IResult> AddMemberAsync(Guid workspaceId, CreateWorkspaceMemberRequest member, HttpContext context,
        WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = MemberValidation.Validate(member);
            if (failures.Count != 0)
            {
                return WorkspaceMembershipProblems.Invalid(context, "member", failures);
            }
            var result = await store.AddMemberAsync(workspaceId, member, actor, cancellationToken);
            return result.Member is { } created
                ? TypedResults.Json(created, statusCode: StatusCodes.Status201Created)
                : WorkspaceMembershipProblems.Mutation(context, result.Status);
        });

    private static Task<IResult> RevokeMemberAsync(Guid workspaceId, Guid memberId, HttpContext context,
        WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor => WorkspaceMembershipProblems.Mutation(context,
            (await store.RevokeMemberAsync(workspaceId, memberId, actor, cancellationToken)).Status));

    private static Task<IResult> GrantAsync([AsParameters] WorkspaceGrantPath path, HttpContext context,
        WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        SetGrantAsync(path, granted: true, context, store, cancellationToken);

    private static Task<IResult> RevokeGrantAsync([AsParameters] WorkspaceGrantPath path, HttpContext context,
        WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        SetGrantAsync(path, granted: false, context, store, cancellationToken);

    private static Task<IResult> SetGrantAsync(WorkspaceGrantPath path, bool granted, HttpContext context,
        WorkspaceMembershipStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async actor =>
        {
            var failures = LayerValidation.Validate(path.LayerId);
            if (failures.Count != 0)
            {
                return WorkspaceMembershipProblems.Invalid(context, "layerId", failures);
            }
            LayerOperation? operation = path.Operation switch
            {
                "discover" => LayerOperation.Discover,
                "query" => LayerOperation.Query,
                "render" => LayerOperation.Render,
                "edit" => LayerOperation.Edit,
                _ => null
            };
            if (operation is null)
            {
                return WorkspaceMembershipProblems.Invalid(context, "operation", ["Use discover, query, render or edit."]);
            }
            var target = new WorkspaceGrantTarget(path.WorkspaceId, path.LayerId, path.MemberId);
            var result = await store.SetGrantAsync(target, operation.Value, granted, actor, cancellationToken);
            return WorkspaceMembershipProblems.Mutation(context, result.Status);
        });

    private static async Task<IResult> ExecuteAsync(HttpContext context, WorkspaceMembershipStore store, Func<WorkspaceMembershipActor, Task<IResult>> operation)
    {
        if (ResolveActor(context) is not { } actor)
        {
            return WorkspaceMembershipProblems.Denied();
        }
        if (!store.Enabled)
        {
            return WorkspaceMembershipProblems.Storage(context);
        }
        try
        {
            return await operation(actor);
        }
        catch (NpgsqlException error) when (!context.RequestAborted.IsCancellationRequested)
        {
            return WorkspaceMembershipProblems.Storage(context, error);
        }
    }

    private static WorkspaceMembershipActor? ResolveActor(HttpContext context) => WorkspaceMembershipAuthority.Resolve(context.User,
        context.RequestServices.GetRequiredService<IOptions<AccessControlOptions>>().Value, context.TraceIdentifier);
}
