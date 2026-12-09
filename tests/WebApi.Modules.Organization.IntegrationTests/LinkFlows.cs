using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.Core.PositionAggregate;
using soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;
using soft.square.net.WebApi.Modules.Organization.IntegrationTests.Data;
using soft.square.net.WebApi.Modules.Organization.UseCases.Feed;
using soft.square.net.WebApi.Modules.Organization.UseCases.Links;
using soft.square.net.WebApi.Modules.Organization.UseCases.Orgs;
using soft.square.net.WebApi.Modules.Organization.UseCases.Persons;
using soft.square.net.WebApi.Modules.Organization.UseCases.Seeds;
using soft.square.net.WebApi.Modules.Organization.UseCases.Units;
using Db = soft.square.net.WebApi.Modules.Organization.IntegrationTests.Data.OrganizationDatabase;

namespace soft.square.net.WebApi.Modules.Organization.IntegrationTests;

/// <summary>
/// Tenant links end to end on SQLite: request, accept (narrowed), decline, change and revoke through the real handlers,
/// the feed entries they write, who may do what, and the replicas of both tenants following them.
/// </summary>
public sealed class LinkFlows : IDisposable
{
    private readonly Db _central = new();
    private readonly ReplicaDatabase _daily;
    private readonly ReplicaDatabase _archive;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public LinkFlows()
    {
        _daily = new ReplicaDatabase(_central, "daily-tenant");
        _archive = new ReplicaDatabase(_central, "archive-tenant");
    }

    public void Dispose()
    {
        _daily.Dispose();
        _archive.Dispose();
        _central.Dispose();
    }

    // Acme: root > Daily (tenant "daily", admin dina) > Desk; root > Central Services (tenant "archive", admin ali) >
    // Central Archive; root > Weekly (no tenant seed).
    private sealed record Tree(OrgDto Org, OrgUnitDto Daily, OrgUnitDto Desk, OrgUnitDto Services, OrgUnitDto CentralArchive, OrgUnitDto Weekly,
        TenantSeedDto DailySeed, TenantSeedDto ArchiveSeed);

    private async Task<Tree> BuildAsync()
    {
        var org = (await _central.Run<CreateOrgHandler, Result<OrgDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateOrgCommand(new CreateOrgRequest("acme", "Acme", "أكمي", [new(Db.Issuer, "customer-admin")])), Ct))).Value;
        var daily = await UnitAsync(org.Id, org.RootUnitId, "sector", "Daily");
        var desk = await UnitAsync(org.Id, daily.Id, "department", "Desk");
        var services = await UnitAsync(org.Id, org.RootUnitId, "sector", "Central Services");
        var archive = await UnitAsync(org.Id, services.Id, "department", "Central Archive");
        var weekly = await UnitAsync(org.Id, org.RootUnitId, "sector", "Weekly");
        var dina = await PersonAsync(org.Id, "dina");
        var ali = await PersonAsync(org.Id, "ali");
        var dailySeed = await SeedAsync(org.Id, daily.Id, "daily", dina.Id);
        var archiveSeed = await SeedAsync(org.Id, services.Id, "archive", ali.Id);
        return new Tree(org, daily, desk, services, archive, weekly, dailySeed, archiveSeed);
    }

    private async Task<OrgUnitDto> UnitAsync(Guid orgId, Guid parentId, string type, string name)
    {
        var result = await _central.Run<CreateUnitHandler, Result<OrgUnitDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateUnitCommand(orgId, new CreateUnitRequest(parentId, type, name, name, null, null, [])), Ct));
        result.IsSuccess.ShouldBeTrue(string.Join("; ", result.Errors));
        return result.Value;
    }

    private async Task<PersonDto> PersonAsync(Guid orgId, string subject) =>
        (await _central.Run<CreatePersonHandler, Result<PersonDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreatePersonCommand(orgId, new CreatePersonRequest(Db.Issuer, subject, subject)), Ct))).Value;

    private async Task<TenantSeedDto> SeedAsync(Guid orgId, Guid unitId, string tenant, Guid admin) =>
        (await _central.Run<CreateSeedHandler, Result<TenantSeedDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateSeedCommand(orgId, new CreateSeedRequest(unitId, "eu-1", tenant, tenant, [$"{tenant}.test"], "pg-1", tenant, ["content"], [admin])), Ct))).Value;

    private Task<Result<TenantLinkDto>> RequestAsync(Tree t, Guid from, Guid to, TestCaller caller, string[]? capabilities = null, LinkSettings? settings = null) =>
        _central.Run<RequestLinkHandler, Result<TenantLinkDto>>(caller,
            h => h.Handle(new RequestLinkCommand(t.Org.Id, new RequestLinkRequest(from, to, capabilities ?? [LinkCapabilities.ArchiveDeposit, LinkCapabilities.ArchiveRead], settings)), Ct));

    private Task<Result<TenantLinkDto>> AcceptAsync(Tree t, Guid linkId, TestCaller caller, IReadOnlyList<string>? capabilities = null) =>
        _central.Run<AcceptLinkHandler, Result<TenantLinkDto>>(caller, h => h.Handle(new AcceptLinkCommand(t.Org.Id, linkId, new AcceptLinkRequest(capabilities)), Ct));

    private Task<Result<TenantLinkDto>> RevokeAsync(Tree t, Guid linkId, TestCaller caller) =>
        _central.Run<RevokeLinkHandler, Result<TenantLinkDto>>(caller, h => h.Handle(new RevokeLinkCommand(t.Org.Id, linkId), Ct));

    private async Task<IReadOnlyList<FeedEntryDto>> LinkEventsAsync(Tree t)
    {
        var feed = await _central.Run<ReadFeedHandler, Result<FeedPage>>(Db.Connector, h => h.Handle(new ReadFeedQuery(t.Org.Id, 0, 50), Ct));
        return [.. feed.Value.Entries.Where(e => e.Type == OrgEvents.TenantLinkChanged)];
    }

    private static readonly TestCaller Dina = Db.User("dina");
    private static readonly TestCaller Ali = Db.User("ali");

    [Fact]
    public async Task ARequestNamesTheTenantsOfItsUnitsAndNeedsRightsOnTheFromUnit()
    {
        var t = await BuildAsync();

        // dina is a unit admin of Daily's root: she may ask from Desk (below it), with the tenants worked out from the units.
        var asked = await RequestAsync(t, t.Desk.Id, t.CentralArchive.Id, Dina, settings: new LinkSettings(LinkVisibility.Organization, 2048));
        asked.IsSuccess.ShouldBeTrue(string.Join("; ", asked.Errors));
        var link = asked.Value;
        (link.State, link.FromSeedId, link.ToSeedId).ShouldBe((TenantLinkState.Requested, t.DailySeed.Id, t.ArchiveSeed.Id));
        link.Capabilities.ShouldBe([LinkCapabilities.ArchiveDeposit, LinkCapabilities.ArchiveRead]);
        link.Settings.ShouldBe(new LinkSettings(LinkVisibility.Organization, 2048));
        // The link names the tenants as the platform does, not only as seeds.
        (link.FromDeploymentId, link.FromTenantId, link.ToDeploymentId, link.ToTenantId).ShouldBe(("eu-1", "daily", "eu-1", "archive"));
        var listed = (await _central.Run<ListLinksHandler, Result<IReadOnlyList<TenantLinkDto>>>(Db.PlatformAdmin, h => h.Handle(new ListLinksQuery(t.Org.Id), Ct))).Value.Single();
        (listed.FromTenantId, listed.ToTenantId, listed.FromDeploymentId, listed.ToDeploymentId).ShouldBe(("daily", "archive", "eu-1", "eu-1"));

        // Not from a unit of the other tenant, and not with ali's rights on the wrong side.
        (await RequestAsync(t, t.CentralArchive.Id, t.Desk.Id, Dina)).Status.ShouldBe(ResultStatus.Forbidden);
        // Same pair again while one is open.
        (await RequestAsync(t, t.Desk.Id, t.CentralArchive.Id, Dina)).Status.ShouldBe(ResultStatus.Conflict);
        // The same tenant on both sides, a unit outside any tenant, an unknown capability.
        (await RequestAsync(t, t.Desk.Id, t.Daily.Id, Db.PlatformAdmin)).IsSuccess.ShouldBeFalse();
        (await RequestAsync(t, t.Weekly.Id, t.CentralArchive.Id, Db.PlatformAdmin)).Status.ShouldBe(ResultStatus.Conflict);
        (await RequestAsync(t, t.Daily.Id, t.CentralArchive.Id, Db.PlatformAdmin, ["archive.delete"])).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task OnlyTheToSideDecidesAndAcceptingMayNarrow()
    {
        var t = await BuildAsync();
        var link = (await RequestAsync(t, t.Desk.Id, t.CentralArchive.Id, Dina)).Value;

        (await AcceptAsync(t, link.Id, Dina)).Status.ShouldBe(ResultStatus.Forbidden); // the asker cannot accept its own request
        (await AcceptAsync(t, link.Id, Ali, [LinkCapabilities.ArchiveRead, "archive.delete"])).Status.ShouldBe(ResultStatus.Invalid);

        var accepted = await AcceptAsync(t, link.Id, Ali, [LinkCapabilities.ArchiveRead]);
        accepted.IsSuccess.ShouldBeTrue(string.Join("; ", accepted.Errors));
        (accepted.Value.State, accepted.Value.DecidedAt).ShouldBe((TenantLinkState.Active, _central.Clock.Now));
        accepted.Value.Capabilities.ShouldBe([LinkCapabilities.ArchiveRead]);

        (await AcceptAsync(t, link.Id, Ali)).Status.ShouldBe(ResultStatus.Invalid); // already decided

        var declined = (await RequestAsync(t, t.Daily.Id, t.Services.Id, Db.PlatformAdmin)).Value;
        (await _central.Run<DeclineLinkHandler, Result<TenantLinkDto>>(Dina, h => h.Handle(new DeclineLinkCommand(t.Org.Id, declined.Id), Ct))).Status.ShouldBe(ResultStatus.Forbidden);
        (await _central.Run<DeclineLinkHandler, Result<TenantLinkDto>>(Ali, h => h.Handle(new DeclineLinkCommand(t.Org.Id, declined.Id), Ct))).Value.State.ShouldBe(TenantLinkState.Declined);
    }

    [Fact]
    public async Task EitherSideRevokesAndTheToSideChangesWhatItAllows()
    {
        var t = await BuildAsync();
        var link = (await RequestAsync(t, t.Daily.Id, t.CentralArchive.Id, Db.PlatformAdmin)).Value;
        (await AcceptAsync(t, link.Id, Ali)).IsSuccess.ShouldBeTrue();

        (await RevokeAsync(t, link.Id, Db.User("nobody"))).Status.ShouldBeOneOf(ResultStatus.Forbidden, ResultStatus.Unauthorized);
        var changed = await _central.Run<UpdateLinkHandler, Result<TenantLinkDto>>(Ali,
            h => h.Handle(new UpdateLinkCommand(t.Org.Id, link.Id, new UpdateLinkRequest([LinkCapabilities.ArchiveRead], new LinkSettings(LinkVisibility.Owner, null))), Ct));
        changed.Value.Capabilities.ShouldBe([LinkCapabilities.ArchiveRead]);
        (await _central.Run<UpdateLinkHandler, Result<TenantLinkDto>>(Dina,
            h => h.Handle(new UpdateLinkCommand(t.Org.Id, link.Id, new UpdateLinkRequest([LinkCapabilities.ArchiveDeposit], null)), Ct))).Status.ShouldBe(ResultStatus.Forbidden);

        var revoked = await RevokeAsync(t, link.Id, Dina); // the asking side may withdraw
        (revoked.Value.State, revoked.Value.RevokedAt).ShouldBe((TenantLinkState.Revoked, _central.Clock.Now));
        (await RevokeAsync(t, link.Id, Ali)).Status.ShouldBe(ResultStatus.Invalid);

        // A revoked pair can ask again.
        (await RequestAsync(t, t.Daily.Id, t.CentralArchive.Id, Dina)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task EveryChangeWritesALinkEventWithTheCapabilities()
    {
        var t = await BuildAsync();
        var link = (await RequestAsync(t, t.Daily.Id, t.CentralArchive.Id, Dina, settings: new LinkSettings(LinkVisibility.Publications, 7))).Value;
        await AcceptAsync(t, link.Id, Ali);
        await RevokeAsync(t, link.Id, Ali);

        var events = await LinkEventsAsync(t);
        events.Count.ShouldBe(3);
        events.Select(e => e.Subject).Distinct().ShouldBe([OrgEvents.LinkSubject(link.Id)]);
        var data = events.Select(e => e.Data.Deserialize<TenantLinkChanged>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!).ToList();
        data.Select(d => d.State).ShouldBe([TenantLinkState.Requested, TenantLinkState.Active, TenantLinkState.Revoked]);
        data.ShouldAllBe(d => d.Capabilities!.SequenceEqual(new[] { LinkCapabilities.ArchiveDeposit, LinkCapabilities.ArchiveRead }));
        data[2].Settings.ShouldBe(new LinkSettings(LinkVisibility.Publications, 7));
        data.ShouldAllBe(d => d.FromTenantId == "daily" && d.ToTenantId == "archive" && d.FromDeploymentId == "eu-1" && d.ToDeploymentId == "eu-1");
        data[0].RequestedAt.ShouldNotBeNull();
        data[2].RevokedAt.ShouldNotBeNull();

        // Stored with its capabilities.
        await using var context = _central.NewContext();
        var stored = await context.Set<Core.TenantLinkAggregate.TenantLink>().SingleAsync(Ct);
        stored.Capabilities.ShouldBe([LinkCapabilities.ArchiveDeposit, LinkCapabilities.ArchiveRead]);
    }

    [Fact]
    public async Task BothTenantsReplicasFollowALinkAndOthersIgnoreIt()
    {
        var t = await BuildAsync();
        var link = (await RequestAsync(t, t.Desk.Id, t.CentralArchive.Id, Dina, settings: new LinkSettings(LinkVisibility.Organization, 4096))).Value;
        await AcceptAsync(t, link.Id, Ali, [LinkCapabilities.ArchiveRead]);

        var dailyBinding = new ReplicaBinding(t.DailySeed.Id, t.Org.Id, t.Daily.Id);
        var archiveBinding = new ReplicaBinding(t.ArchiveSeed.Id, t.Org.Id, t.Services.Id);
        await _daily.SyncAsync(dailyBinding, Ct);
        await _archive.SyncAsync(archiveBinding, Ct);

        foreach (var replica in new[] { _daily, _archive })
        {
            var links = await new ReplicaUnitDirectory(replica.NewContext()).LinksAsync(Ct);
            var seen = links.Single();
            (seen.Id, seen.State, seen.FromSeedId, seen.ToSeedId).ShouldBe((link.Id, TenantLinkState.Active, t.DailySeed.Id, t.ArchiveSeed.Id));
            (seen.FromDeploymentId, seen.FromTenantId, seen.ToDeploymentId, seen.ToTenantId).ShouldBe(("eu-1", "daily", "eu-1", "archive"));
            seen.Capabilities.ShouldBe([LinkCapabilities.ArchiveRead]);
            seen.Settings.ShouldBe(new LinkSettings(LinkVisibility.Organization, 4096));
            seen.Allows(LinkCapabilities.ArchiveRead).ShouldBeTrue();
            seen.Allows(LinkCapabilities.ArchiveDeposit).ShouldBeFalse(); // narrowed at accept
            seen.DecidedAt.ShouldNotBeNull();
        }

        // Revoking reaches both replicas, and the link no longer allows anything.
        await RevokeAsync(t, link.Id, Ali);
        await _daily.SyncAsync(dailyBinding, Ct);
        await _archive.SyncAsync(archiveBinding, Ct);
        foreach (var replica in new[] { _daily, _archive })
        {
            var seen = (await new ReplicaUnitDirectory(replica.NewContext()).LinksAsync(Ct)).Single();
            seen.State.ShouldBe(TenantLinkState.Revoked);
            seen.Allows(LinkCapabilities.ArchiveRead).ShouldBeFalse();
            seen.RevokedAt.ShouldNotBeNull();
        }

        // A tenant the link does not name (Weekly's own replica) never stores it.
        var weekly = await _central.Run<CreateSeedHandler, Result<TenantSeedDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateSeedCommand(t.Org.Id, new CreateSeedRequest(t.Weekly.Id, "eu-1", "weekly", "weekly", [], "pg-1", "weekly")), Ct));
        using var third = new ReplicaDatabase(_central, "weekly-tenant");
        await third.SyncAsync(new ReplicaBinding(weekly.Value.Id, t.Org.Id, t.Weekly.Id), Ct);
        (await new ReplicaUnitDirectory(third.NewContext()).LinksAsync(Ct)).ShouldBeEmpty();
    }
}
