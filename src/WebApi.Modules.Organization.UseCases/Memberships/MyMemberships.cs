using soft.square.net.WebApi.Modules.Organization.Core.MembershipAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.OrgAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.OrgUnitAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PersonAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PositionAggregate;

namespace soft.square.net.WebApi.Modules.Organization.UseCases.Memberships;

/// <summary>
/// The caller's own current memberships, in every org where their token's issuer and subject is a person: what the
/// "Job and units" section of their account page shows. It asks for no permission, and returns nothing about anyone else.
/// A caller from a foreign tenant sees only the orgs that tenant belongs to, as everywhere.
/// </summary>
public sealed record MyMembershipsQuery : IQuery<Result<IReadOnlyList<MyMembershipDto>>>;

public sealed class MyMembershipsHandler(
    IOrgAccess access,
    IReadRepository<Person> persons,
    IReadRepository<Org> orgs,
    IReadRepository<Membership> memberships,
    IReadRepository<OrgUnit> units,
    IReadRepository<PositionDefinition> positions,
    TimeProvider clock) : IQueryHandler<MyMembershipsQuery, Result<IReadOnlyList<MyMembershipDto>>>
{
    public async ValueTask<Result<IReadOnlyList<MyMembershipDto>>> Handle(MyMembershipsQuery query, CancellationToken ct)
    {
        if (!access.IsSignedIn) return Result<IReadOnlyList<MyMembershipDto>>.Unauthorized("Sign in first.");
        var now = clock.GetUtcNow();
        var mine = new List<MyMembershipDto>();
        foreach (var person in await persons.ListAsync(new PersonsOfIdentitySpec(access.Caller.Issuer!, access.Caller.Subject!), ct))
        {
            var rights = await access.ForOrgAsync(person.OrgId, ct);
            if (!rights.IsSuccess || !rights.Value.CanRead) continue;
            var active = (await memberships.ListAsync(new MembershipsSpec(person.OrgId, personId: person.Id), ct))
                .Where(m => m.IsActiveAt(now)).ToList();
            if (active.Count == 0) continue;

            var org = await orgs.FirstOrDefaultAsync(new OrgByIdSpec(person.OrgId), ct);
            if (org is null) continue;
            var unitById = (await units.ListAsync(new UnitsByIdsSpec(person.OrgId, [.. active.Select(m => m.UnitId).Distinct()]), ct))
                .ToDictionary(u => u.Id);
            var positionById = (await positions.ListAsync(new PositionsOfOrgSpec(person.OrgId), ct)).ToDictionary(p => p.Id);
            foreach (var m in active)
            {
                if (!unitById.TryGetValue(m.UnitId, out var unit)) continue;
                var position = m.PositionId is { } id ? positionById.GetValueOrDefault(id) : null;
                mine.Add(new MyMembershipDto(m.Id, org.Id, org.NameEn, org.NameAr, unit.Id, unit.NameEn, unit.NameAr,
                    position?.NameEn, position?.NameAr, person.Employee?.JobTitle, m.Primary, m.From, m.To));
            }
        }
        // The primary membership first.
        return mine.OrderBy(m => m.OrgNameEn, StringComparer.OrdinalIgnoreCase).ThenByDescending(m => m.Primary).ThenBy(m => m.From).ToList();
    }
}
