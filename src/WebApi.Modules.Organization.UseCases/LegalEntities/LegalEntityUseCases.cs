using System.Text.Json;
using soft.square.net.WebApi.Modules.Organization.Core;
using soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.MembershipAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.OrgAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.OrgUnitAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PersonAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PositionAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.TenantSeedAggregate;

namespace soft.square.net.WebApi.Modules.Organization.UseCases.LegalEntities;

// A tenant's legal entity (who runs the site in law), one record per tenant seed. Read by the seed's managers and
// readers, written by customer admins and by whoever holds org.legal-entity.manage on the seed's root unit. Every save is
// a feed entry (each tenant's replica follows) and an audit entry (who, when, what changed), in the same save.

/// <summary>What the admin pages of a seed's legal entity need: the seed, its root unit, and the caller's rights over it.</summary>
public sealed class LegalEntityScope(IOrgAccess access, IReadRepository<TenantSeed> seeds, IReadRepository<OrgUnit> units)
{
    public sealed record Found(OrgRights Rights, TenantSeed Seed, OrgUnit Root, bool CanManage, bool CanRead);

    public async Task<Result<Found>> FindAsync(Guid orgId, string seedId, CancellationToken ct)
    {
        var rights = await access.ForOrgAsync(orgId, ct);
        if (!rights.IsSuccess) return rights.Fail<Found>();
        var seed = await seeds.FirstOrDefaultAsync(new SeedByIdSpec(seedId), ct);
        if (seed is null || seed.OrgId != orgId) return Result<Found>.NotFound($"There is no seed {seedId}.");
        var root = await units.FirstOrDefaultAsync(new UnitByIdSpec(orgId, seed.RootUnitId), ct);
        if (root is null) return Result<Found>.NotFound($"There is no unit {seed.RootUnitId}.");
        var manage = rights.Value.Can(OrgPermissions.LegalEntityManage, root.Path);
        var read = manage || rights.Value.IsServiceClient || rights.Value.Can(OrgPermissions.LegalEntityRead, root.Path);
        return new Found(rights.Value, seed, root, manage, read);
    }
}

/// <summary>
/// Names the responsible person of a legal entity: the person picked, or else the head of the chosen unit (the org's root
/// unit when none is chosen), see <see cref="UnitHeads"/>. Null when nobody is.
/// </summary>
public sealed class LegalEntityResponsible(
    IReadRepository<OrgUnit> units, IReadRepository<Membership> memberships, IReadRepository<PositionDefinition> positions, IReadRepository<Person> persons,
    TimeProvider clock)
{
    public async Task<Result<LegalEntity.Resolved?>> ResolveAsync(Org org, Guid? unitId, Guid? personId, CancellationToken ct)
    {
        var unit = await units.FirstOrDefaultAsync(new UnitByIdSpec(org.Id, unitId ?? org.RootUnitId), ct);
        if (unit is null) return Result<LegalEntity.Resolved?>.Invalid(new ValidationError("ResponsibleUnitId", $"There is no unit {unitId} in this org."));

        if (personId is { } pick)
        {
            var chosen = await persons.FirstOrDefaultAsync(new PersonByIdSpec(org.Id, pick), ct);
            if (chosen is null) return Result<LegalEntity.Resolved?>.Invalid(new ValidationError("ResponsiblePersonId", $"There is no person {pick} in this org."));
            return Result<LegalEntity.Resolved?>.Success(new LegalEntity.Resolved(chosen.Id, chosen.DisplayName, unit.Id, IsOverride: true));
        }

        var head = await HeadOfAsync(org.Id, unit.Id, ct);
        return Result<LegalEntity.Resolved?>.Success(head is null ? null : new LegalEntity.Resolved(head.Value.Person.Id, head.Value.Person.DisplayName, unit.Id, IsOverride: false));
    }

    /// <summary>The head of a unit (see <see cref="UnitHeads"/>) and the position they head it by; null when it has none.</summary>
    public async Task<(Person Person, PositionDefinition? Position)?> HeadOfAsync(Guid orgId, Guid unitId, CancellationToken ct)
    {
        var members = await memberships.ListAsync(new MembershipsSpec(orgId, unitId: unitId), ct);
        var withPosition = members.Where(m => m.PositionId is not null).ToList();
        var byId = withPosition.Count == 0
            ? new Dictionary<Guid, PositionDefinition>()
            : (await positions.ListAsync(new PositionsByIdsSpec([.. withPosition.Select(m => m.PositionId!.Value).Distinct()]), ct)).ToDictionary(p => p.Id);
        var head = UnitHeads.PickCandidate(withPosition.Select(m => new UnitHeads.Candidate(m.PersonId, byId.GetValueOrDefault(m.PositionId!.Value)?.Key, m.From, m.To, m.Primary)), clock.GetUtcNow());
        if (head is null) return null;
        var person = await persons.FirstOrDefaultAsync(new PersonByIdSpec(orgId, head.Value.PersonId), ct);
        if (person is null) return null;
        var position = withPosition.Where(m => m.PersonId == person.Id).Select(m => byId.GetValueOrDefault(m.PositionId!.Value)).FirstOrDefault(p => p?.Key == head.Value.PositionKey);
        return (person, position);
    }
}

/// <summary>
/// Names the signer of the platform apps' developer terms: the head of the chosen unit, else of the org's Development unit
/// (<see cref="SignerUnits"/>). Null when there is no such unit or it has no head. An unknown chosen unit is a validation error.
/// </summary>
public sealed class LegalEntitySigner(IReadRepository<OrgUnit> units, LegalEntityResponsible heads)
{
    public async Task<Result<SignerDto?>> ResolveAsync(Org org, Guid? unitId, CancellationToken ct)
    {
        OrgUnit? unit;
        string rule;
        if (unitId is { } chosen)
        {
            unit = await units.FirstOrDefaultAsync(new UnitByIdSpec(org.Id, chosen), ct);
            if (unit is null) return Result<SignerDto?>.Invalid(new ValidationError("SignerUnitId", $"There is no unit {chosen} in this org."));
            rule = SignerUnitRules.Chosen;
        }
        else
        {
            var found = SignerUnits.Find(await units.ListAsync(new UnitsOfOrgSpec(org.Id), ct));
            if (found is null) return Result<SignerDto?>.Success(null);
            (unit, rule) = (found.Value.Unit, found.Value.Rule);
        }

        if (await heads.HeadOfAsync(org.Id, unit.Id, ct) is not { } head) return Result<SignerDto?>.Success(null);
        return Result<SignerDto?>.Success(new SignerDto(head.Person.Id, head.Person.DisplayName, head.Position?.Key, head.Position?.NameEn, head.Position?.NameAr,
            unit.Id, unit.NameEn, unit.NameAr, rule));
    }
}

/// <summary>A tenant's legal entity; an empty record (version 0) when it was never saved.</summary>
public sealed record GetLegalEntityQuery(Guid OrgId, string SeedId) : IQuery<Result<LegalEntityDto>>;

public sealed class GetLegalEntityHandler(LegalEntityScope scope, IReadRepository<LegalEntity> entities, LegalEntityResponsible responsible, LegalEntitySigner signer)
    : IQueryHandler<GetLegalEntityQuery, Result<LegalEntityDto>>
{
    public async ValueTask<Result<LegalEntityDto>> Handle(GetLegalEntityQuery query, CancellationToken ct)
    {
        var found = await scope.FindAsync(query.OrgId, query.SeedId, ct);
        if (!found.IsSuccess) return found.Fail<LegalEntityDto>();
        if (!found.Value.CanRead) return Refusals.Forbidden<LegalEntityDto>("read this tenant's legal entity");

        var entity = await entities.FirstOrDefaultAsync(new LegalEntityOfSeedSpec(query.SeedId), ct);
        if (entity is null)
        {
            // Nothing saved yet: still say who would be responsible, so the form can show it.
            var empty = LegalEntityDto.Empty(query.SeedId, query.OrgId);
            var head = await responsible.ResolveAsync(found.Value.Rights.Org, null, null, ct);
            var sign = await signer.ResolveAsync(found.Value.Rights.Org, null, ct);
            return empty with { ResponsiblePerson = head.IsSuccess ? head.Value?.ToPerson() : null, Signer = sign.IsSuccess ? sign.Value : null };
        }
        // The head of the unit as of now: saving again makes the replicas show the same person.
        var now = await responsible.ResolveAsync(found.Value.Rights.Org, entity.ResponsibleUnitId, entity.ResponsiblePersonId, ct);
        var signNow = await signer.ResolveAsync(found.Value.Rights.Org, entity.SignerUnitId, ct);
        return entity.ToDto(now.IsSuccess ? now.Value : null, signNow.IsSuccess ? signNow.Value : null, signNow.IsSuccess);
    }
}

/// <summary>Saves a tenant's legal entity (customer admins, or <c>org.legal-entity.manage</c> on the seed's root unit).</summary>
public sealed record UpdateLegalEntityCommand(Guid OrgId, string SeedId, UpdateLegalEntityRequest Request) : ICommand<Result<LegalEntityDto>>;

public sealed class UpdateLegalEntityHandler(
    LegalEntityScope scope, IReadRepository<LegalEntity> entities, IReadRepository<Person> persons, LegalEntityResponsible responsible, LegalEntitySigner signer,
    IOrgStore store, OrgFeed feed, IOrgAccess access, TimeProvider clock) : ICommandHandler<UpdateLegalEntityCommand, Result<LegalEntityDto>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async ValueTask<Result<LegalEntityDto>> Handle(UpdateLegalEntityCommand command, CancellationToken ct)
    {
        var found = await scope.FindAsync(command.OrgId, command.SeedId, ct);
        if (!found.IsSuccess) return found.Fail<LegalEntityDto>();
        if (!found.Value.CanManage) return Refusals.Forbidden<LegalEntityDto>("change this tenant's legal entity");

        var r = command.Request;
        var entity = await entities.FirstOrDefaultAsync(new LegalEntityOfSeedSpec(command.SeedId), ct);
        if (r.Version != (entity?.Version ?? 0))
            return Result<LegalEntityDto>.Conflict($"The legal entity is at version {entity?.Version ?? 0}, not {r.Version}; reload it and try again.");
        var who = await responsible.ResolveAsync(found.Value.Rights.Org, r.ResponsibleUnitId, r.ResponsiblePersonId, ct);
        if (!who.IsSuccess) return who.Fail<LegalEntityDto>();
        var sign = await signer.ResolveAsync(found.Value.Rights.Org, r.SignerUnitId, ct);
        if (!sign.IsSuccess) return sign.Fail<LegalEntityDto>();

        var before = entity?.Version ?? 0;
        LegalEntity saved;
        IReadOnlyList<LegalEntityFieldChange> changes;
        try
        {
            (saved, changes) = LegalEntity.Apply(entity, command.OrgId, command.SeedId, r, who.Value, sign.Value, access.Caller.Issuer ?? "", access.Caller.Subject ?? "", clock.GetUtcNow());
        }
        catch (DomainException e) { return Result<LegalEntityDto>.Invalid(new ValidationError("LegalEntity", e.Message)); }

        if (saved.Version == before) return saved.ToDto(who.Value, sign.Value, true); // nothing changed: no new version, no audit

        var byName = (await persons.FirstOrDefaultAsync(new PersonByIdentitySpec(command.OrgId, saved.UpdatedByIssuer, saved.UpdatedBySubject), ct))?.DisplayName;
        if (entity is null) store.Add(saved);
        store.Add(LegalEntityAuditEntry.Create(saved, byName, JsonSerializer.Serialize(changes, Json)));
        feed.LegalEntityChanged(saved, found.Value.Root.Path);
        await store.SaveAsync(ct);
        return saved.ToDto(who.Value, sign.Value, true);
    }
}

/// <summary>The audit trail of a tenant's legal entity, newest first (managers and readers).</summary>
public sealed record ListLegalEntityAuditQuery(Guid OrgId, string SeedId, int Take = 100) : IQuery<Result<IReadOnlyList<LegalEntityAuditDto>>>;

public sealed class ListLegalEntityAuditHandler(LegalEntityScope scope, IReadRepository<LegalEntityAuditEntry> audit)
    : IQueryHandler<ListLegalEntityAuditQuery, Result<IReadOnlyList<LegalEntityAuditDto>>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async ValueTask<Result<IReadOnlyList<LegalEntityAuditDto>>> Handle(ListLegalEntityAuditQuery query, CancellationToken ct)
    {
        var found = await scope.FindAsync(query.OrgId, query.SeedId, ct);
        if (!found.IsSuccess) return found.Fail<IReadOnlyList<LegalEntityAuditDto>>();
        if (!found.Value.CanRead) return Refusals.Forbidden<IReadOnlyList<LegalEntityAuditDto>>("read this tenant's legal entity history");

        var entries = await audit.ListAsync(new LegalEntityAuditSpec(query.SeedId, Math.Clamp(query.Take, 1, 500)), ct);
        return entries.Select(a => new LegalEntityAuditDto(a.Id, a.SeedId, a.At, a.ByIssuer, a.BySubject, a.ByName, a.Version,
            JsonSerializer.Deserialize<List<LegalEntityFieldChange>>(a.Changes, Json) ?? [])).ToList();
    }
}
