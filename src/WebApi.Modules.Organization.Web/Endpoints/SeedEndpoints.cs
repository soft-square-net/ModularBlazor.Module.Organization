using soft.square.net.WebApi.Modules.Organization.UseCases.Feed;
using soft.square.net.WebApi.Modules.Organization.UseCases.LegalEntities;
using soft.square.net.WebApi.Modules.Organization.UseCases.Links;
using soft.square.net.WebApi.Modules.Organization.UseCases.Seeds;

namespace soft.square.net.WebApi.Modules.Organization.Web.Endpoints;

/// <summary>Tenant seeds: /orgs/{orgId}/seeds for the org's admins, /seeds for the deployments' connectors.</summary>
public static class SeedEndpoints
{
    public static void MapOrg(IEndpointRouteBuilder seeds)
    {
        seeds.MapGet("/", async Task<Results<Ok<IReadOnlyList<TenantSeedDto>>, ProblemHttpResult>> (Guid orgId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListSeedsQuery(orgId), ct)).ToOkResult())
            .WithName("Organization_ListSeeds").WithSummary("The org's tenant seeds with their status as the hosts report it.");

        seeds.MapPost("/", async Task<Results<Created<TenantSeedDto>, ProblemHttpResult>> (Guid orgId, CreateSeedRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateSeedCommand(orgId, request), ct)).ToCreatedResult(s => $"seeds/{s.Id}"))
            .WithName("Organization_CreateSeed").WithSummary("A tenant for a unit; its admins become unit admins of it (customer admins).");

        seeds.MapPut("/{seedId}", async Task<Results<Ok<TenantSeedDto>, ProblemHttpResult>> (Guid orgId, string seedId, UpdateSeedRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateSeedCommand(orgId, seedId, request), ct)).ToOkResult())
            .WithName("Organization_UpdateSeed").WithSummary("A new version of the seed, which the host reconciles again.");

        // The tenant's legal entity (one per seed): the privacy, terms and data-deletion pages and the social Connect buttons read it.
        seeds.MapGet("/{seedId}/legal-entity", async Task<Results<Ok<LegalEntityDto>, ProblemHttpResult>> (Guid orgId, string seedId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new GetLegalEntityQuery(orgId, seedId), ct)).ToOkResult())
            .WithName("Organization_GetLegalEntity").WithSummary("The tenant's legal entity; an empty record (version 0) while none was saved (org.legal-entity.read or .manage on the seed's root unit).");

        seeds.MapPut("/{seedId}/legal-entity", async Task<Results<Ok<LegalEntityDto>, ProblemHttpResult>> (Guid orgId, string seedId, UpdateLegalEntityRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateLegalEntityCommand(orgId, seedId, request), ct)).ToOkResult())
            .WithName("Organization_UpdateLegalEntity").WithSummary("Saves the tenant's legal entity: validated, audited, and sent to the tenant's replica (customer admins, or org.legal-entity.manage on the seed's root unit).");

        seeds.MapGet("/{seedId}/legal-entity/audit", async Task<Results<Ok<IReadOnlyList<LegalEntityAuditDto>>, ProblemHttpResult>> (Guid orgId, string seedId, ISender sender, CancellationToken ct, int take = 100) =>
                (await sender.Send(new ListLegalEntityAuditQuery(orgId, seedId, take), ct)).ToOkResult())
            .WithName("Organization_ListLegalEntityAudit").WithSummary("Who changed the tenant's legal entity, when, and which fields (newest first).");
    }

    public static void MapDeployment(IEndpointRouteBuilder seeds)
    {
        seeds.MapGet("/", async Task<Results<Ok<IReadOnlyList<DeploymentSeedDto>>, ProblemHttpResult>> (string deployment, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListDeploymentSeedsQuery(deployment), ct)).ToOkResult())
            .WithName("Organization_ListDeploymentSeeds").WithSummary("The seeds of a deployment, as its connector pulls them (service clients).");

        seeds.MapPost("/{seedId}/reports", async Task<Results<NoContent, ProblemHttpResult>> (string seedId, SeedReportRequest report, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReportSeedCommand(seedId, report), ct)).ToNoContentResult())
            .WithName("Organization_ReportSeed").WithSummary("The host's outcome for one version of a seed (service clients).");
    }
}

/// <summary>/orgs/{orgId}/events (the feed) and /orgs/{orgId}/links.</summary>
public static class FeedEndpoints
{
    public static void Map(IEndpointRouteBuilder org)
    {
        org.MapGet("/events", async Task<Results<Ok<FeedPage>, ProblemHttpResult>> (Guid orgId, ISender sender, CancellationToken ct, long after = 0, int take = 200) =>
                (await sender.Send(new ReadFeedQuery(orgId, after, take), ct)).ToOkResult())
            .WithName("Organization_ReadFeed").WithSummary("The org's org.* events after a cursor, in order (connectors and customer admins).");

        org.MapGet("/links", async Task<Results<Ok<IReadOnlyList<TenantLinkDto>>, ProblemHttpResult>> (Guid orgId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ListLinksQuery(orgId), ct)).ToOkResult())
            .WithName("Organization_ListLinks").WithSummary("The org's links between sibling tenants and what each allows (capabilities and settings).");

        org.MapPost("/links", async Task<Results<Created<TenantLinkDto>, ProblemHttpResult>> (Guid orgId, RequestLinkRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RequestLinkCommand(orgId, request), ct)).ToCreatedResult(l => $"links/{l.Id}"))
            .WithName("Organization_RequestLink").WithSummary("Asks for a link from a unit of one tenant to a unit of another, with the capabilities wanted.");

        org.MapPost("/links/{linkId:guid}/accept", async Task<Results<Ok<TenantLinkDto>, ProblemHttpResult>> (Guid orgId, Guid linkId, AcceptLinkRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new AcceptLinkCommand(orgId, linkId, request), ct)).ToOkResult())
            .WithName("Organization_AcceptLink").WithSummary("The to side accepts a requested link, optionally with fewer capabilities.");

        org.MapPost("/links/{linkId:guid}/decline", async Task<Results<Ok<TenantLinkDto>, ProblemHttpResult>> (Guid orgId, Guid linkId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeclineLinkCommand(orgId, linkId), ct)).ToOkResult())
            .WithName("Organization_DeclineLink").WithSummary("The to side declines a requested link.");

        org.MapPost("/links/{linkId:guid}/revoke", async Task<Results<Ok<TenantLinkDto>, ProblemHttpResult>> (Guid orgId, Guid linkId, ISender sender, CancellationToken ct) =>
                (await sender.Send(new RevokeLinkCommand(orgId, linkId), ct)).ToOkResult())
            .WithName("Organization_RevokeLink").WithSummary("Revokes an active link (either side): what it allowed stops at once.");

        org.MapPut("/links/{linkId:guid}", async Task<Results<Ok<TenantLinkDto>, ProblemHttpResult>> (Guid orgId, Guid linkId, UpdateLinkRequest request, ISender sender, CancellationToken ct) =>
                (await sender.Send(new UpdateLinkCommand(orgId, linkId, request), ct)).ToOkResult())
            .WithName("Organization_UpdateLink").WithSummary("Changes the capabilities and settings of a requested or active link (the to side).");
    }
}
