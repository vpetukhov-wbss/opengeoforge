using GeoGateway.Api.Features.Administration.Workspaces.Configuration;
using GeoGateway.Api.Features.Administration.Workspaces.Configuration.Rules;
using GeoGateway.Api.Features.Administration.Workspaces.Data;
using GeoGateway.Api.Features.Administration.Workspaces.Rules;
using GeoGateway.Api.Validation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenGeoForge.Contracts.Administration.Workspaces.Models;
using OpenGeoForge.Contracts.Administration.Workspaces.Requests;
using OpenGeoForge.Contracts.Administration.Workspaces.Responses;

namespace GeoGateway.Api.Features.Administration.Workspaces;

internal static class WorkspaceDirectoryEndpoints
{
    private static readonly ValidatingRule<WorkspacePageRequest> PageValidation = new(new WorkspacePageRule());
    private static readonly ValidatingRule<WorkspaceMetadata> MetadataValidation =
        new(new WorkspaceSlugRule(), new WorkspaceDisplayNameRule(), new WorkspaceDescriptionRule());
    private static readonly ValidatingRule<Guid> VersionValidation = new(new WorkspaceVersionRule());

    internal static void AddWorkspaceDirectory(this IServiceCollection services)
    {
        services.AddSingleton<IValidationRule<WorkspaceDirectoryOptions>, WorkspaceDatabaseEndpointRule>();
        services.AddSingleton<IValidationRule<WorkspaceDirectoryOptions>, WorkspaceDatabaseSecretRule>();
        services.AddSingleton<IValidationRule<WorkspaceDirectoryOptions>, WorkspaceAuditSecretRule>();
        services.AddSingleton<IValidateOptions<WorkspaceDirectoryOptions>, RuleOptionsValidator<WorkspaceDirectoryOptions>>();
        services.AddOptions<WorkspaceDirectoryOptions>().BindConfiguration(WorkspaceDirectoryOptions.SectionName).ValidateOnStart();
        services.AddSingleton<WorkspaceDirectoryStore>();
    }

    internal static void MapWorkspaceDirectory(this RouteGroupBuilder group)
    {
        var workspaces = group.MapGroup("/workspaces");
        workspaces.MapGet("", ListAsync)
            .WithName("ListWorkspaces").WithSummary("List a page of workspaces")
            .WithDescription("Requires ogf.admin.platform.read. Sorted by permanent workspace ID. Pass nextCursor as after to continue. No-store.")
            .Produces<WorkspaceListResponse>().WithDirectoryAccess(PlatformAdminAccess.ReadScope);
        workspaces.MapGet("/{workspaceId}", GetAsync)
            .WithName("GetWorkspace").WithSummary("Read a workspace by its permanent ID")
            .WithDescription("Requires ogf.admin.platform.read. The response includes the current version for subsequent changes. No-store.")
            .Produces<WorkspaceResponse>().ProducesProblem(StatusCodes.Status404NotFound).WithDirectoryAccess(PlatformAdminAccess.ReadScope);
        workspaces.MapPost("", CreateAsync)
            .WithName("CreateWorkspace").WithSummary("Create an active workspace")
            .WithDescription("Requires ogf.admin.platform.write. The slug must be unique. Returns a permanent ID, version and Location. No-store.")
            .Produces<WorkspaceResponse>(StatusCodes.Status201Created).WithDirectoryWrite();
        workspaces.MapPut("/{workspaceId}", UpdateAsync)
            .WithName("UpdateWorkspace").WithSummary("Replace a workspace's metadata")
            .WithDescription("Requires ogf.admin.platform.write and the current version. A stale version or duplicate slug returns 409. No-store.")
            .Produces<WorkspaceResponse>().ProducesProblem(StatusCodes.Status404NotFound).WithDirectoryWrite();
        workspaces.MapPost("/{workspaceId}/pause", PauseAsync)
            .WithName("PauseWorkspace").WithSummary("Pause an active workspace")
            .WithDescription("Requires ogf.admin.platform.write and the current version. Paused or stale workspaces return 409. No-store.")
            .Produces<WorkspaceResponse>().ProducesProblem(StatusCodes.Status404NotFound).WithDirectoryWrite();
        workspaces.MapPost("/{workspaceId}/resume", ResumeAsync)
            .WithName("ResumeWorkspace").WithSummary("Reactivate a paused workspace")
            .WithDescription("Requires ogf.admin.platform.write and the current version. Active or stale workspaces return 409. No-store.")
            .Produces<WorkspaceResponse>().ProducesProblem(StatusCodes.Status404NotFound).WithDirectoryWrite();
    }

    private static RouteHandlerBuilder WithDirectoryAccess(this RouteHandlerBuilder endpoint, string scope) => endpoint
        .RequireAuthorization(scope).DescribeAdministrativeAccess()
        .ProducesValidationProblem().ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static RouteHandlerBuilder WithDirectoryWrite(this RouteHandlerBuilder endpoint) => endpoint
        .WithDirectoryAccess(PlatformAdminAccess.WriteScope).WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
        .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status413PayloadTooLarge)
        .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

    private static Task<IResult> ListAsync([AsParameters] WorkspacePageRequest page, HttpContext context,
        WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async () =>
        {
            var failures = PageValidation.Validate(page);
            return failures.Count == 0 ? TypedResults.Ok(await store.ListAsync(page, cancellationToken)) :
                WorkspaceProblems.Invalid(context, "limit", failures);
        });

    private static Task<IResult> GetAsync(Guid workspaceId, HttpContext context, WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async () =>
            await store.GetAsync(workspaceId, cancellationToken) is { } workspace ? TypedResults.Ok(workspace) : WorkspaceProblems.NotFound(context));

    private static Task<IResult> CreateAsync(WorkspaceMetadata metadata, HttpContext context, WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async () =>
        {
            var failures = MetadataValidation.Validate(metadata);
            if (failures.Count != 0)
            {
                return WorkspaceProblems.Invalid(context, "metadata", failures);
            }

            var result = await store.CreateAsync(metadata, WorkspaceActor.From(context), cancellationToken);
            return result.Workspace is { } workspace
                ? TypedResults.CreatedAtRoute(workspace, "GetWorkspace", new { workspaceId = workspace.Id })
                : WorkspaceProblems.FromMutation(context, result.Status);
        });

    private static Task<IResult> UpdateAsync(Guid workspaceId, UpdateWorkspaceRequest update, HttpContext context,
        WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async () =>
        {
            var failures = VersionValidation.Validate(update.Version);
            if (failures.Count != 0)
            {
                return WorkspaceProblems.Invalid(context, "version", failures);
            }

            failures = update.Metadata is null ? ["Workspace metadata is required."] : MetadataValidation.Validate(update.Metadata);
            return failures.Count == 0
                ? Updated(context, await store.UpdateAsync(workspaceId, update, WorkspaceActor.From(context), cancellationToken))
                : WorkspaceProblems.Invalid(context, "metadata", failures);
        });

    private static Task<IResult> PauseAsync(Guid workspaceId, SetWorkspaceStateRequest request, HttpContext context,
        WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        SetStateAsync(workspaceId, request, WorkspaceState.Paused, context, store, cancellationToken);

    private static Task<IResult> ResumeAsync(Guid workspaceId, SetWorkspaceStateRequest request, HttpContext context,
        WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        SetStateAsync(workspaceId, request, WorkspaceState.Active, context, store, cancellationToken);

    private static Task<IResult> SetStateAsync(Guid workspaceId, SetWorkspaceStateRequest request, WorkspaceState state, HttpContext context,
        WorkspaceDirectoryStore store, CancellationToken cancellationToken) =>
        ExecuteAsync(context, store, async () =>
        {
            var failures = VersionValidation.Validate(request.Version);
            return failures.Count == 0
                ? Updated(context, await store.SetStateAsync(workspaceId, request.Version, state, WorkspaceActor.From(context), cancellationToken))
                : WorkspaceProblems.Invalid(context, "version", failures);
        });

    private static IResult Updated(HttpContext context, WorkspaceMutationResult result) =>
        result.Workspace is { } workspace ? TypedResults.Ok(workspace) : WorkspaceProblems.FromMutation(context, result.Status);

    private static async Task<IResult> ExecuteAsync(HttpContext context, WorkspaceDirectoryStore store, Func<Task<IResult>> operation)
    {
        if (!store.Enabled)
        {
            return WorkspaceProblems.Unavailable(context);
        }
        try
        {
            return await operation();
        }
        catch (NpgsqlException error) when (!context.RequestAborted.IsCancellationRequested)
        {
            return error.InnerException is TimeoutException ||
                   error.SqlState is PostgresErrorCodes.QueryCanceled or PostgresErrorCodes.LockNotAvailable
                ? WorkspaceProblems.Timeout(context)
                : WorkspaceProblems.Unavailable(context);
        }
    }
}
