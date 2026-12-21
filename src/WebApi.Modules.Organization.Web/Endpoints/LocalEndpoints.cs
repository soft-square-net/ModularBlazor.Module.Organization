using soft.square.net.WebApi.Modules.Organization.UseCases.Local;

namespace soft.square.net.WebApi.Modules.Organization.Web.Endpoints;

/// <summary>/local/units: the current tenant's slice of its org tree, from this deployment's replica (IUnitDirectory).</summary>
public static class LocalEndpoints
{
    public static void Map(IEndpointRouteBuilder units)
    {
        units.MapGet("/", async Task<Results<Ok<IReadOnlyList<DirectoryUnitDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListLocalUnitsQuery(), ct)).ToOkResult())
            .WithName("Organization_ListLocalUnits").WithSummary("The tenant's units and its root unit's ancestors, root first (from the replica).");

        units.MapGet("/{unitId:guid}", async Task<Results<Ok<DirectoryUnitDto>, ProblemHttpResult>> (Guid unitId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLocalUnitQuery(unitId), ct)).ToOkResult())
            .WithName("Organization_GetLocalUnit").WithSummary("One unit of the tenant (or an ancestor of its root unit).");

        units.MapGet("/{unitId:guid}/ancestors", async Task<Results<Ok<IReadOnlyList<DirectoryUnitDto>>, ProblemHttpResult>> (Guid unitId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLocalAncestorsQuery(unitId), ct)).ToOkResult())
            .WithName("Organization_GetLocalAncestors").WithSummary("A unit's ancestors, root first.");

        units.MapGet("/{unitId:guid}/categories", async Task<Results<Ok<IReadOnlyList<string>>, ProblemHttpResult>> (Guid unitId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLocalCategoriesQuery(unitId), ct)).ToOkResult())
            .WithName("Organization_GetLocalCategories").WithSummary("A unit's post categories: its own (a Section), or those of the tenant's units below it.");

        units.MapGet("/{unitId:guid}/members", async Task<Results<Ok<IReadOnlyList<DirectoryMemberDto>>, ProblemHttpResult>> (Guid unitId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLocalMembersQuery(unitId), ct)).ToOkResult())
            .WithName("Organization_GetLocalMembers").WithSummary("A unit's memberships (org.read on the unit or above it).");
    }

    /// <summary>/local/links: the tenant's links to other tenants, from the replica.</summary>
    public static void MapLinks(IEndpointRouteBuilder links) =>
        links.MapGet("/", async Task<Results<Ok<IReadOnlyList<TenantLinkDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListLocalLinksQuery(), ct)).ToOkResult())
            .WithName("Organization_ListLocalLinks").WithSummary("The links that name this tenant, with their state, capabilities and settings (from the replica).");

    /// <summary>/local/legal-entity: the tenant's legal entity, from the replica.</summary>
    public static void MapLegalEntity(IEndpointRouteBuilder entity) =>
        entity.MapGet("/", async Task<Results<Ok<LegalEntityDto>, ProblemHttpResult>> (ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLocalLegalEntityQuery(), ct)).ToOkResult())
            .WithName("Organization_GetLocalLegalEntity").WithSummary("The tenant's legal entity (from the replica); an empty record (version 0) while none was saved, 404 when the tenant has no org seed.");

    /// <summary>/local/people: the tenant's people for the Organization user picker (org.read on the units searched).</summary>
    public static void MapPeople(IEndpointRouteBuilder people)
    {
        people.MapPost("/search", async Task<Results<Ok<LocalPeoplePage>, ProblemHttpResult>> (LocalPeopleRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new SearchLocalPeopleQuery(request), ct)).ToOkResult())
            .WithName("Organization_SearchLocalPeople")
            .WithSummary("The tenant's people with a current membership, each once: by name, unit (and sub-units) and position. Email addresses and the member status come from the platform's member search.");

        people.MapGet("/positions", async Task<Results<Ok<IReadOnlyList<LocalPositionDto>>, ProblemHttpResult>> (ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListLocalPositionsQuery(), ct)).ToOkResult())
            .WithName("Organization_ListLocalPositions")
            .WithSummary("The positions of the tenant's org (org.read in some scope), for the user picker's position filter.");
    }
}
