using soft.square.net.WebApi.Modules.Organization.Core;
using soft.square.net.WebApi.Modules.Organization.Core.OrgUnitAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.TenantLinkAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.TenantSeedAggregate;

namespace soft.square.net.WebApi.Modules.Organization.UseCases.Links;

// Tenant links: a unit of one tenant (from) asks to work with a unit of another (to). The to side accepts, declines,
// changes or revokes; the from side may revoke too. Every change is a feed entry, so each tenant's replica follows.

/// <summary>
/// Asks for a link (customer admins, or <c>org.links.manage</c> on the from unit). Each unit's tenant is the one it
/// owns or inherits; both units must have one, and they must be different tenants.
/// </summary>
public sealed record RequestLinkCommand(Guid OrgId, RequestLinkRequest Request) : ICommand<Result<TenantLinkDto>>;

public sealed class RequestLinkHandler(IOrgAccess access, IReadRepository<OrgUnit> units, IReadRepository<TenantLink> links, IReadRepository<TenantSeed> seeds, IOrgStore store, OrgFeed feed, TimeProvider clock)
    : ICommandHandler<RequestLinkCommand, Result<TenantLinkDto>>
{
    public async ValueTask<Result<TenantLinkDto>> Handle(RequestLinkCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var rights = await access.ForOrgAsync(command.OrgId, ct);
        if (!rights.IsSuccess) return rights.Fail<TenantLinkDto>();
        var from = await units.FirstOrDefaultAsync(new UnitByIdSpec(command.OrgId, r.FromUnitId), ct);
        if (from is null) return Result<TenantLinkDto>.NotFound($"There is no unit {r.FromUnitId}.");
        var to = await units.FirstOrDefaultAsync(new UnitByIdSpec(command.OrgId, r.ToUnitId), ct);
        if (to is null) return Result<TenantLinkDto>.NotFound($"There is no unit {r.ToUnitId}.");
        if (!rights.Value.Can(OrgPermissions.LinksManage, from.Path)) return Refusals.Forbidden<TenantLinkDto>("request a link for this unit");

        var fromSeed = await LinkSeeds.OwnerSeedAsync(units, command.OrgId, from, ct);
        var toSeed = await LinkSeeds.OwnerSeedAsync(units, command.OrgId, to, ct);
        if (fromSeed is null) return Result<TenantLinkDto>.Conflict($"Unit '{from.NameEn}' is not in a tenant: no unit on its path owns one.");
        if (toSeed is null) return Result<TenantLinkDto>.Conflict($"Unit '{to.NameEn}' is not in a tenant: no unit on its path owns one.");

        var open = (await links.ListAsync(new LinksOfOrgSpec(command.OrgId), ct))
            .Any(l => l.FromUnitId == from.Id && l.ToUnitId == to.Id && l.State is TenantLinkState.Requested or TenantLinkState.Active);
        if (open) return Result<TenantLinkDto>.Conflict("These units already have a requested or active link; change or revoke it first.");

        TenantLink link;
        try { link = TenantLink.Request(command.OrgId, fromSeed, from.Id, toSeed, to.Id, clock.GetUtcNow(), r.Capabilities, r.Settings); }
        catch (DomainException e) { return Result<TenantLinkDto>.Invalid(new ValidationError("Link", e.Message)); }
        var ids = await LinkSeeds.LoadAsync(seeds, [link], ct);
        store.Add(link);
        feed.LinkChanged(link, ids);
        await store.SaveAsync(ct);
        return link.ToDto(ids);
    }
}

/// <summary>Accepts a requested link, optionally with fewer capabilities (customer admins, or <c>org.links.manage</c> on the to unit).</summary>
public sealed record AcceptLinkCommand(Guid OrgId, Guid LinkId, AcceptLinkRequest Request) : ICommand<Result<TenantLinkDto>>;

public sealed class AcceptLinkHandler(LinkDecisions decisions, TimeProvider clock) : ICommandHandler<AcceptLinkCommand, Result<TenantLinkDto>>
{
    public ValueTask<Result<TenantLinkDto>> Handle(AcceptLinkCommand command, CancellationToken ct) =>
        decisions.DecideAsync(command.OrgId, command.LinkId, toSide: true, link => link.Accept(clock.GetUtcNow(), command.Request.Capabilities, command.Request.Settings), ct);
}

/// <summary>Declines a requested link (the to side).</summary>
public sealed record DeclineLinkCommand(Guid OrgId, Guid LinkId) : ICommand<Result<TenantLinkDto>>;

public sealed class DeclineLinkHandler(LinkDecisions decisions, TimeProvider clock) : ICommandHandler<DeclineLinkCommand, Result<TenantLinkDto>>
{
    public ValueTask<Result<TenantLinkDto>> Handle(DeclineLinkCommand command, CancellationToken ct) =>
        decisions.DecideAsync(command.OrgId, command.LinkId, toSide: true, link => link.Decline(clock.GetUtcNow()), ct);
}

/// <summary>Revokes an active link: what it allowed stops at once (either side).</summary>
public sealed record RevokeLinkCommand(Guid OrgId, Guid LinkId) : ICommand<Result<TenantLinkDto>>;

public sealed class RevokeLinkHandler(LinkDecisions decisions, TimeProvider clock) : ICommandHandler<RevokeLinkCommand, Result<TenantLinkDto>>
{
    public ValueTask<Result<TenantLinkDto>> Handle(RevokeLinkCommand command, CancellationToken ct) =>
        decisions.DecideAsync(command.OrgId, command.LinkId, toSide: false, link => link.Revoke(clock.GetUtcNow()), ct);
}

/// <summary>Changes the capabilities and settings of a requested or active link (the to side).</summary>
public sealed record UpdateLinkCommand(Guid OrgId, Guid LinkId, UpdateLinkRequest Request) : ICommand<Result<TenantLinkDto>>;

public sealed class UpdateLinkHandler(LinkDecisions decisions) : ICommandHandler<UpdateLinkCommand, Result<TenantLinkDto>>
{
    public ValueTask<Result<TenantLinkDto>> Handle(UpdateLinkCommand command, CancellationToken ct) =>
        decisions.DecideAsync(command.OrgId, command.LinkId, toSide: true, link => link.Change(command.Request.Capabilities, command.Request.Settings), ct);
}

/// <summary>
/// The shared steps of a decision on an existing link: find it, check who may (the to unit's managers; for a revoke
/// also the from unit's), apply it, append the feed entry, save. A refused rule of the aggregate is a 400.
/// </summary>
public sealed class LinkDecisions(IOrgAccess access, IReadRepository<OrgUnit> units, IReadRepository<TenantLink> links, IReadRepository<TenantSeed> seeds, IOrgStore store, OrgFeed feed)
{
    public async ValueTask<Result<TenantLinkDto>> DecideAsync(Guid orgId, Guid linkId, bool toSide, Action<TenantLink> apply, CancellationToken ct)
    {
        var rights = await access.ForOrgAsync(orgId, ct);
        if (!rights.IsSuccess) return rights.Fail<TenantLinkDto>();
        var link = await links.FirstOrDefaultAsync(new LinkByIdSpec(orgId, linkId), ct);
        if (link is null) return Result<TenantLinkDto>.NotFound($"There is no link {linkId}.");

        var to = await units.FirstOrDefaultAsync(new UnitByIdSpec(orgId, link.ToUnitId), ct);
        var from = toSide ? null : await units.FirstOrDefaultAsync(new UnitByIdSpec(orgId, link.FromUnitId), ct);
        var allowed = rights.Value.Administers
            || (to is not null && rights.Value.Can(OrgPermissions.LinksManage, to.Path))
            || (from is not null && rights.Value.Can(OrgPermissions.LinksManage, from.Path));
        if (!allowed) return Refusals.Forbidden<TenantLinkDto>(toSide ? "decide on a link to this unit" : "revoke this link");

        try { apply(link); }
        catch (DomainException e) { return Result<TenantLinkDto>.Invalid(new ValidationError("Link", e.Message)); }
        var ids = await LinkSeeds.LoadAsync(seeds, [link], ct);
        feed.LinkChanged(link, ids);
        await store.SaveAsync(ct);
        return link.ToDto(ids);
    }
}

/// <summary>Which tenant a unit lives in.</summary>
public static class LinkSeeds
{
    /// <summary>
    /// The seeds the links name, by seed id, for the deployment and tenant ids of a link's two sides. A seed's ids never
    /// change, so they are read, not stored on the link.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, TenantSeed>> LoadAsync(IReadRepository<TenantSeed> seeds, IEnumerable<TenantLink> links, CancellationToken ct)
    {
        var ids = links.SelectMany(l => new[] { l.FromSeedId, l.ToSeedId }).Distinct(StringComparer.Ordinal).ToList();
        if (ids.Count == 0) return new Dictionary<string, TenantSeed>();
        return (await seeds.ListAsync(new SeedsByIdsSpec(ids), ct)).ToDictionary(s => s.Id, StringComparer.Ordinal);
    }

    /// <summary>The seed id of the tenant <paramref name="unit"/> lives in (its own, or its nearest owning ancestor's); null when none.</summary>
    public static async Task<string?> OwnerSeedAsync(IReadRepository<OrgUnit> units, Guid orgId, OrgUnit unit, CancellationToken ct)
    {
        var ancestors = await units.ListAsync(new UnitsByIdsSpec(orgId, [.. UnitTenancy.AncestorIds(unit)]), ct);
        return UnitTenancy.Owner(unit, ancestors)?.SeedId;
    }
}
