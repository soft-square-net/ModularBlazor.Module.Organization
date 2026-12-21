using Microsoft.EntityFrameworkCore;
using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PositionAggregate;
using soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;
using soft.square.net.WebApi.Modules.Organization.IntegrationTests.Data;
using soft.square.net.WebApi.Modules.Organization.UseCases.Feed;
using soft.square.net.WebApi.Modules.Organization.UseCases.LegalEntities;
using soft.square.net.WebApi.Modules.Organization.UseCases.Memberships;
using soft.square.net.WebApi.Modules.Organization.UseCases.Orgs;
using soft.square.net.WebApi.Modules.Organization.UseCases.Persons;
using soft.square.net.WebApi.Modules.Organization.UseCases.Positions;
using soft.square.net.WebApi.Modules.Organization.UseCases.Seeds;
using soft.square.net.WebApi.Modules.Organization.UseCases.Units;
using Db = soft.square.net.WebApi.Modules.Organization.IntegrationTests.Data.OrganizationDatabase;

namespace soft.square.net.WebApi.Modules.Organization.IntegrationTests;

/// <summary>
/// A tenant's legal entity end to end on SQLite: the empty record, saving it through the real handlers (validation, version,
/// audit, who may), the head of the root unit or of another unit as the responsible person, the feed entry, and the
/// tenant's replica and reader following it.
/// </summary>
public sealed class LegalEntityFlows : IDisposable
{
    private readonly Db _central = new();
    private readonly ReplicaDatabase _replica;
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public LegalEntityFlows() => _replica = new ReplicaDatabase(_central, "daily-tenant");

    public void Dispose()
    {
        _replica.Dispose();
        _central.Dispose();
    }

    private static readonly TestCaller Boss = Db.User("customer-admin");
    private static readonly TestCaller Dina = Db.User("dina");   // unit admin of Daily (the tenant's root)
    private static readonly TestCaller Wafa = Db.User("wafa");   // a person of the org with no position

    // Acme: root (headed by hana, manager) > Daily (tenant "daily", admin dina; headed by dina) ; wafa, no position.
    private sealed record Tree(OrgDto Org, OrgUnitDto Daily, TenantSeedDto Seed, PersonDto Hana, PersonDto Dina, PersonDto Wafa);

    private async Task<Tree> BuildAsync()
    {
        var org = (await _central.Run<CreateOrgHandler, Result<OrgDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateOrgCommand(new CreateOrgRequest("acme", "Acme", "أكمي", [new(Db.Issuer, "customer-admin")])), Ct))).Value;
        var daily = (await _central.Run<CreateUnitHandler, Result<OrgUnitDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateUnitCommand(org.Id, new CreateUnitRequest(org.RootUnitId, "sector", "Daily", "اليومية", null, null, [])), Ct))).Value;
        var hana = await PersonAsync(org.Id, "hana", "Hana Head");
        var dina = await PersonAsync(org.Id, "dina", "Dina Daily");
        var wafa = await PersonAsync(org.Id, "wafa", "Wafa Writer");
        var manager = (await _central.Run<ListPositionsHandler, Result<IReadOnlyList<PositionDto>>>(Db.PlatformAdmin, h => h.Handle(new ListPositionsQuery(org.Id), Ct)))
            .Value.Single(p => p.Key == PositionDefinition.ManagerKey);
        var made = await _central.Run<CreateMembershipHandler, Result<MembershipDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateMembershipCommand(org.Id, new CreateMembershipRequest(hana.Id, org.RootUnitId, manager.Id, Primary: true)), Ct));
        made.IsSuccess.ShouldBeTrue(string.Join("; ", made.Errors));
        var seed = (await _central.Run<CreateSeedHandler, Result<TenantSeedDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateSeedCommand(org.Id, new CreateSeedRequest(daily.Id, "eu-1", "daily", "daily", ["daily.test"], "pg-1", "daily", ["content"], [dina.Id])), Ct))).Value;
        return new Tree(org, daily, seed, hana, dina, wafa);
    }

    private async Task<PersonDto> PersonAsync(Guid orgId, string subject, string name) =>
        (await _central.Run<CreatePersonHandler, Result<PersonDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreatePersonCommand(orgId, new CreatePersonRequest(Db.Issuer, subject, name)), Ct))).Value;

    private Task<Result<LegalEntityDto>> GetAsync(Tree t, TestCaller caller) =>
        _central.Run<GetLegalEntityHandler, Result<LegalEntityDto>>(caller, h => h.Handle(new GetLegalEntityQuery(t.Org.Id, t.Seed.Id), Ct));

    private Task<Result<LegalEntityDto>> SaveAsync(Tree t, TestCaller caller, UpdateLegalEntityRequest request) =>
        _central.Run<UpdateLegalEntityHandler, Result<LegalEntityDto>>(caller, h => h.Handle(new UpdateLegalEntityCommand(t.Org.Id, t.Seed.Id, request), Ct));

    private static UpdateLegalEntityRequest Full(int version, Guid? unitId = null, Guid? personId = null) => new(
        "شركة الأخبار اليومية", "Daily News Co.", "اليومية", "The Daily", "CR-1234", "TAX-99", "eg", "1 Press St, Cairo", [new("News.Example.com", true), new("www.news.example.com", false)],
        unitId, personId, "Legal@Example.com", "+20 2 1234 5678",
        "https://news.example.com/privacy", "https://news.example.com/terms", null, version);

    [Fact]
    public async Task ATenantWithoutARecordReadsAnEmptyOneAndSayingWhoWouldBeResponsible()
    {
        var t = await BuildAsync();

        var empty = (await GetAsync(t, Boss)).Value;
        (empty.Version, empty.SeedId, empty.OrgId, empty.LegalNameEn).ShouldBe((0, t.Seed.Id, t.Org.Id, null));
        empty.ResponsiblePerson.ShouldBe(new ResponsiblePersonDto(t.Hana.Id, "Hana Head", t.Org.RootUnitId, false));
        LegalEntityCompleteness.Missing(empty).ShouldContain(LegalEntityFields.LegalName);
    }

    [Fact]
    public async Task SavingNormalizesValidatesAndAuditsEveryChange()
    {
        var t = await BuildAsync();

        var saved = await SaveAsync(t, Boss, Full(0));
        saved.IsSuccess.ShouldBeTrue(string.Join("; ", saved.Errors));
        var e = saved.Value;
        (e.Version, e.CountryCode, e.PrimaryDomain, e.ContactEmail, e.UpdatedBy).ShouldBe((1, "EG", "news.example.com", "legal@example.com", "customer-admin"));
        e.Domains.ShouldBe([new("news.example.com", true), new("www.news.example.com", false)]);
        e.ResponsiblePerson.ShouldBe(new ResponsiblePersonDto(t.Hana.Id, "Hana Head", t.Org.RootUnitId, false)); // the org head: nobody chose a unit
        LegalEntityCompleteness.Missing(e).ShouldBeEmpty();
        LegalEntityCompleteness.Missing(e, requirePageUrls: true).ShouldBe([LegalEntityFields.DataDeletionUrl]);

        // The same values again change nothing: no new version, no audit entry.
        (await SaveAsync(t, Boss, Full(1))).Value.Version.ShouldBe(1);

        var second = await SaveAsync(t, Boss, Full(1) with { Address = "2 Press St, Cairo", TaxId = null });
        second.Value.Version.ShouldBe(2);

        var audit = (await _central.Run<ListLegalEntityAuditHandler, Result<IReadOnlyList<LegalEntityAuditDto>>>(Boss,
            h => h.Handle(new ListLegalEntityAuditQuery(t.Org.Id, t.Seed.Id), Ct))).Value;
        audit.Select(a => a.Version).ShouldBe([2, 1]);
        audit[0].BySubject.ShouldBe("customer-admin");
        audit[0].At.ShouldBe(_central.Clock.Now);
        audit[0].Changes.ShouldBe([new(LegalEntityFields.TaxId, "TAX-99", null), new(LegalEntityFields.Address, "1 Press St, Cairo", "2 Press St, Cairo")], ignoreOrder: true);
        audit[1].Changes.Select(c => c.Field).ShouldContain(LegalEntityFields.LegalNameAr);
    }

    [Theory]
    [InlineData("CountryCode", "EGY")]
    [InlineData("Domains", "https://news.example.com")]
    [InlineData("Domains", "news")]
    [InlineData("ContactEmail", "not-an-email")]
    [InlineData("ContactEmail", "a@b.com, c@d.com")]
    [InlineData("ContactPhone", "call me")]
    [InlineData("PrivacyPolicyUrl", "http://news.example.com/privacy")]
    [InlineData("TermsUrl", "/terms")]
    [InlineData("LegalNameEn", "201 characters")]
    public async Task InvalidValuesAreRefusedWithANonSavedRecord(string field, string value)
    {
        var t = await BuildAsync();
        var request = Full(0);
        request = field switch
        {
            "CountryCode" => request with { CountryCode = value },
            "Domains" => request with { Domains = [new(value, true)] },
            "ContactEmail" => request with { ContactEmail = value },
            "ContactPhone" => request with { ContactPhone = value },
            "PrivacyPolicyUrl" => request with { PrivacyPolicyUrl = value },
            "TermsUrl" => request with { TermsUrl = value },
            _ => request with { LegalNameEn = new string('x', 201) },
        };

        var result = await SaveAsync(t, Boss, request);

        result.Status.ShouldBe(ResultStatus.Invalid);
        (await GetAsync(t, Boss)).Value.Version.ShouldBe(0);
    }

    [Fact]
    public async Task AStaleVersionIsRefused()
    {
        var t = await BuildAsync();
        (await SaveAsync(t, Boss, Full(0))).IsSuccess.ShouldBeTrue();

        var stale = await SaveAsync(t, Boss, Full(0) with { Address = "elsewhere" });

        stale.Status.ShouldBe(ResultStatus.Conflict);
        stale.Errors.Single().ShouldContain("version 1");
    }

    [Fact]
    public async Task ResponsibleIsTheHeadOfTheChosenUnitOrAPickedPerson()
    {
        var t = await BuildAsync();

        // The press-owner unit is Daily, headed by dina (a unit admin by the seed) ...
        var unit = (await SaveAsync(t, Boss, Full(0, unitId: t.Daily.Id))).Value;
        unit.ResponsiblePerson.ShouldBe(new ResponsiblePersonDto(t.Dina.Id, "Dina Daily", t.Daily.Id, false));

        // ... a picked person overrides the head ...
        var picked = (await SaveAsync(t, Boss, Full(1, unitId: t.Daily.Id, personId: t.Wafa.Id))).Value;
        picked.ResponsiblePerson.ShouldBe(new ResponsiblePersonDto(t.Wafa.Id, "Wafa Writer", t.Daily.Id, true));

        // ... and a unit or person of another org is refused.
        (await SaveAsync(t, Boss, Full(2, unitId: Guid.NewGuid()))).Status.ShouldBe(ResultStatus.Invalid);
        (await SaveAsync(t, Boss, Full(2, personId: Guid.NewGuid()))).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ASeedAdminManagesItAndAPlainMemberOnlySeesNothing()
    {
        var t = await BuildAsync();

        // dina is a unit admin of the tenant's root unit: the default unit-admin position has the new permissions.
        (await SaveAsync(t, Dina, Full(0))).IsSuccess.ShouldBeTrue();
        (await GetAsync(t, Dina)).IsSuccess.ShouldBeTrue();

        // wafa has no position: she may neither read nor change it.
        (await GetAsync(t, Wafa)).Status.ShouldBe(ResultStatus.Forbidden);
        (await SaveAsync(t, Wafa, Full(1) with { Address = "x" })).Status.ShouldBe(ResultStatus.Forbidden);
        // The connector (a service client) reads, never writes.
        (await GetAsync(t, Db.Connector)).IsSuccess.ShouldBeTrue();
        (await SaveAsync(t, Db.Connector, Full(1) with { Address = "x" })).Status.ShouldBe(ResultStatus.Forbidden);
        // An unknown seed.
        (await _central.Run<GetLegalEntityHandler, Result<LegalEntityDto>>(Boss, h => h.Handle(new GetLegalEntityQuery(t.Org.Id, "nope"), Ct))).Status.ShouldBe(ResultStatus.NotFound);
    }

    private async Task<OrgUnitDto> DevelopmentUnitAsync(Tree t, string name = "Development", string nameAr = "التطوير")
    {
        var unit = (await _central.Run<CreateUnitHandler, Result<OrgUnitDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateUnitCommand(t.Org.Id, new CreateUnitRequest(t.Org.RootUnitId, "sector", name, nameAr, null, null, [])), Ct))).Value;
        var admin = (await _central.Run<ListPositionsHandler, Result<IReadOnlyList<PositionDto>>>(Db.PlatformAdmin, h => h.Handle(new ListPositionsQuery(t.Org.Id), Ct)))
            .Value.Single(p => p.Key == PositionDefinition.UnitAdminKey);
        var made = await _central.Run<CreateMembershipHandler, Result<MembershipDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateMembershipCommand(t.Org.Id, new CreateMembershipRequest(t.Wafa.Id, unit.Id, admin.Id, Primary: true)), Ct));
        made.IsSuccess.ShouldBeTrue(string.Join("; ", made.Errors));
        return unit;
    }

    [Fact]
    public async Task TheSignerIsTheHeadOfTheChosenUnitElseOfTheDevelopmentUnitAndStaysOptional()
    {
        var t = await BuildAsync();

        // No Development unit and none chosen: no signer, and only the platform-apps check misses it.
        var none = (await SaveAsync(t, Boss, Full(0))).Value;
        (none.Signer, none.SignerUnitId).ShouldBe((null, null));
        LegalEntityCompleteness.Missing(none).ShouldBeEmpty();
        LegalEntityCompleteness.MissingForPlatformApps(none).ShouldBe([LegalEntityFields.Signer]);

        // A unit named Development appears: the signer is read from its head at once (no re-save needed) ...
        var dev = await DevelopmentUnitAsync(t);
        var read = (await GetAsync(t, Boss)).Value;
        read.Signer.ShouldBe(new SignerDto(t.Wafa.Id, "Wafa Writer", PositionDefinition.UnitAdminKey, "Unit admin", "مسؤول الوحدة", dev.Id, "Development", "التطوير", SignerUnitRules.Name));
        read.SignerUnitId.ShouldBeNull();
        read.Version.ShouldBe(1); // ... and the stored record still shows the old one until saved.

        // Saving stores it, as a new version with the Signer in the audit.
        var saved = (await SaveAsync(t, Boss, Full(1))).Value;
        (saved.Version, saved.Signer!.PersonId).ShouldBe((2, t.Wafa.Id));
        LegalEntityCompleteness.MissingForPlatformApps(saved).ShouldBeEmpty();

        // Choosing a unit wins over the default.
        var chosen = (await SaveAsync(t, Boss, Full(2) with { SignerUnitId = t.Daily.Id })).Value;
        chosen.Signer.ShouldBe(new SignerDto(t.Dina.Id, "Dina Daily", PositionDefinition.UnitAdminKey, "Unit admin", "مسؤول الوحدة", t.Daily.Id, "Daily", "اليومية", SignerUnitRules.Chosen));
        chosen.SignerUnitId.ShouldBe(t.Daily.Id);

        var audit = (await _central.Run<ListLegalEntityAuditHandler, Result<IReadOnlyList<LegalEntityAuditDto>>>(Boss,
            h => h.Handle(new ListLegalEntityAuditQuery(t.Org.Id, t.Seed.Id), Ct))).Value;
        audit.Select(a => a.Version).ShouldBe([3, 2, 1]);
        audit[0].Changes.Select(c => c.Field).ShouldBe([LegalEntityFields.SignerUnitId, LegalEntityFields.Signer], ignoreOrder: true);
        audit[1].Changes.ShouldBe([new(LegalEntityFields.Signer, null, "Wafa Writer (Development)")]);

        // An unknown unit is refused.
        (await SaveAsync(t, Boss, Full(3) with { SignerUnitId = Guid.NewGuid() })).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ADevelopmentUnitMarkedByATagBeatsOneOnlyNamedSoAndAUnitWithoutAHeadGivesNoSigner()
    {
        var t = await BuildAsync();
        var named = await DevelopmentUnitAsync(t);
        var tagged = (await _central.Run<CreateUnitHandler, Result<OrgUnitDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateUnitCommand(t.Org.Id, new CreateUnitRequest(t.Org.RootUnitId, "sector", "Platform", "المنصة", ["Development"], null, [])), Ct))).Value;

        var read = (await GetAsync(t, Boss)).Value;
        (read.Signer, read.SignerUnitId).ShouldBe((null, null)); // the tagged unit is found first, and it has no head
        named.Id.ShouldNotBe(tagged.Id);
    }

    [Fact]
    public async Task EachSaveIsAFeedEntryAndTheTenantsReplicaAndReaderFollowIt()
    {
        var t = await BuildAsync();
        var binding = new ReplicaBinding(t.Seed.Id, t.Org.Id, t.Daily.Id);
        await _replica.SyncAsync(binding, Ct);
        // Before anything was saved: an empty record of the tenant.
        var before = await new ReplicaLegalEntityReader(_replica.NewContext()).GetAsync(Ct);
        (before!.Version, before.SeedId, before.OrgId).ShouldBe((0, t.Seed.Id, t.Org.Id));

        var dev = await DevelopmentUnitAsync(t);
        await SaveAsync(t, Boss, Full(0, unitId: t.Daily.Id));
        await SaveAsync(t, Boss, Full(1, unitId: t.Daily.Id) with { DisplayNameEn = "Daily" });
        var feed = (await _central.Run<ReadFeedHandler, Result<FeedPage>>(Db.Connector, h => h.Handle(new ReadFeedQuery(t.Org.Id, 0, 100), Ct)))
            .Value.Entries.Where(e => e.Type == OrgEvents.LegalEntityChanged).ToList();
        feed.Count.ShouldBe(2);
        feed[0].Subject.ShouldBe(OrgEvents.LegalEntitySubject(t.Seed.Id));

        await _replica.SyncAsync(binding, Ct);
        var seen = (await new ReplicaLegalEntityReader(_replica.NewContext()).GetAsync(Ct))!;
        (seen.Version, seen.DisplayNameEn, seen.CountryCode, seen.PrimaryDomain, seen.LegalNameAr).ShouldBe((2, "Daily", "EG", "news.example.com", "شركة الأخبار اليومية"));
        seen.Domains.ShouldBe([new("news.example.com", true), new("www.news.example.com", false)]);
        seen.ResponsiblePerson.ShouldBe(new ResponsiblePersonDto(t.Dina.Id, "Dina Daily", t.Daily.Id, false));
        LegalEntityCompleteness.Missing(seen).ShouldBeEmpty();
        seen.SignerUnitId.ShouldBeNull();
        seen.Signer.ShouldBe(new SignerDto(t.Wafa.Id, "Wafa Writer", PositionDefinition.UnitAdminKey, "Unit admin", "مسؤول الوحدة", dev.Id, "Development", "التطوير", SignerUnitRules.Name));
        LegalEntityCompleteness.MissingForPlatformApps(seen).ShouldBeEmpty();
        // Syncing again changes nothing.
        await _replica.SyncAsync(binding, Ct);
        (await new ReplicaLegalEntityReader(_replica.NewContext()).GetAsync(Ct))!.Version.ShouldBe(2);
    }

    [Fact]
    public async Task AnotherTenantsReplicaNeverGetsTheRecordAndATenantWithoutASeedHasNone()
    {
        var t = await BuildAsync();
        var other = (await _central.Run<CreateSeedHandler, Result<TenantSeedDto>>(Db.PlatformAdmin,
            h => h.Handle(new CreateSeedCommand(t.Org.Id, new CreateSeedRequest(t.Org.RootUnitId, "eu-1", "weekly", "weekly", [], "pg-1", "weekly")), Ct))).Value;
        await SaveAsync(t, Boss, Full(0));

        using var weekly = new ReplicaDatabase(_central, "weekly-tenant");
        await weekly.SyncAsync(new ReplicaBinding(other.Id, t.Org.Id, t.Org.RootUnitId), Ct);

        var seen = (await new ReplicaLegalEntityReader(weekly.NewContext()).GetAsync(Ct))!;
        (seen.SeedId, seen.Version, seen.LegalNameEn).ShouldBe((other.Id, 0, null));
        await using var context = weekly.NewContext();
        (await context.LegalEntity.AnyAsync(Ct)).ShouldBeFalse();

        // A replica that was never bound to a seed: no answer at all.
        using var unbound = new ReplicaDatabase(_central, "unbound");
        (await new ReplicaLegalEntityReader(unbound.NewContext()).GetAsync(Ct)).ShouldBeNull();
    }
}
