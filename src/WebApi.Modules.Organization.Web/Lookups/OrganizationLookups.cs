using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts.Lookups;
using soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;

namespace soft.square.net.WebApi.Modules.Organization.Web.Lookups;

/// <summary>
/// The module's lookups (<c>GET /api/organization/lookups/{name}</c>), from the current tenant's replica. Each one needs
/// <c>org.read</c>. The unit lookups and the people lookup list only the units the caller may read
/// (<see cref="ReadableUnits"/>).
/// <list type="bullet">
/// <item><c>organization.people</c>: the tenant's people with a current membership, once each. Key = the user id (the
/// person's subject, what a user field stores), text = the display name, columns = the unit and position of their
/// primary membership (else the oldest current one). Filters <c>unit</c> (eq: that membership's unit, picked from
/// <c>organization.units</c>), <c>unitTree</c> (startsWith a unit's path, picked from <c>organization.unit-paths</c>:
/// that unit and the units below it) and <c>position</c> (eq: a position key, picked from <c>organization.positions</c>).
/// No email addresses: the Organization user picker (<c>/api/organization/local/people/search</c>) adds them through the
/// platform's member search, which decides who may see them.</item>
/// <item><c>organization.units</c>: the tenant's units as a tree. Key = the unit id, text = the name (en, ar). Without
/// <c>parent</c> it lists the top units the caller may read; with it, the units one level below. Filter
/// <c>typeKey</c> (the unit type's key, e.g. <c>section</c>).</item>
/// <item><c>organization.unit-paths</c>: the same units and tree, keyed by the unit's path. Pick one for a
/// <c>startsWith</c> filter on a path, which selects that unit and the units below it.</item>
/// <item><c>organization.positions</c>: the org's positions. Key = the position key, text = the name (en, ar).</item>
/// </list>
/// Removed units leave the replica, so their keys no longer resolve. Positions are never removed.
/// </summary>
public sealed class OrganizationLookups : ILookupModule
{
    public const string People = "people";
    public const string Units = "units";
    public const string UnitPathsName = "unit-paths";
    public const string Positions = "positions";

    public const string Prefix = "organization.";

    public void Register(ILookupBuilder lookups)
    {
        lookups.For<PeopleLookupRow>(People)
            .Label("People", "The organization's people in this tenant (their user ids), with their unit and position.")
            .Permission(OrganizationPermissions.Read)
            .Source(PeopleLookupRow.Query)
            .Key(r => r.UserId)
            .Text(r => r.DisplayName)
            .SearchOn(nameof(PeopleLookupRow.DisplayName))
            .FilterOn(nameof(PeopleLookupRow.Unit), "Unit", Prefix + Units)
            .FilterOn(nameof(PeopleLookupRow.UnitTree), "Unit and sub-units", Prefix + UnitPathsName)
            .FilterOn(nameof(PeopleLookupRow.Position), "Position", Prefix + Positions)
            .Columns(nameof(PeopleLookupRow.UnitName), nameof(PeopleLookupRow.UnitNameAr), nameof(PeopleLookupRow.Position),
                nameof(PeopleLookupRow.PositionName), nameof(PeopleLookupRow.PositionNameAr));

        lookups.For<UnitLookupRow>(Units)
            .Label("Units", "The organization's units in this tenant (their ids), as a tree.")
            .Permission(OrganizationPermissions.Read)
            .Source(UnitLookupRow.Query)
            .Key(u => u.Id)
            .Text(u => u.NameEn)
            .Text("ar", u => u.NameAr)
            .SearchOn(nameof(UnitLookupRow.NameEn), nameof(UnitLookupRow.NameAr))
            .Hierarchy(nameof(UnitLookupRow.ParentId))
            .FilterOn(nameof(UnitLookupRow.TypeKey), "Unit type")
            .Columns(nameof(UnitLookupRow.TypeKey));

        lookups.For<UnitLookupRow>(UnitPathsName)
            .Label("Unit and sub-units", "The organization's units in this tenant (their paths), as a tree. A path selects the unit and the units below it.")
            .Permission(OrganizationPermissions.Read)
            .Source(UnitLookupRow.Query)
            .Key(u => u.Path)
            .Text(u => u.NameEn)
            .Text("ar", u => u.NameAr)
            .SearchOn(nameof(UnitLookupRow.NameEn), nameof(UnitLookupRow.NameAr))
            .Hierarchy(nameof(UnitLookupRow.ParentPath))
            .FilterOn(nameof(UnitLookupRow.TypeKey), "Unit type")
            .Columns(nameof(UnitLookupRow.TypeKey));

        lookups.For<PositionReplica>(Positions)
            .Label("Positions", "The organization's positions (their keys).")
            .Permission(OrganizationPermissions.Read)
            .Source(s => s.GetRequiredService<ReplicaDbContext>().Positions.AsNoTracking())
            .Key(p => p.Key)
            .Text(p => p.NameEn)
            .Text("ar", p => p.NameAr)
            .SearchOn(nameof(PositionReplica.NameEn), nameof(PositionReplica.NameAr), nameof(PositionReplica.Key));
    }
}

/// <summary>
/// The tenant's units a caller may read: its own units (its root unit and the units below it) that the caller holds
/// <c>org.read</c> on, directly or on a unit above them. A tenant-wide grant reads all of them. The lookup sources are
/// synchronous, so the caller's scopes (cached by the host) and the unit paths are read synchronously.
/// </summary>
public static class ReadableUnits
{
    public static List<Guid> Of(IServiceProvider services)
    {
        var db = services.GetRequiredService<ReplicaDbContext>();
        var scopes = services.GetRequiredService<IAccessScopes>().ScopesAsync(OrganizationPermissions.Read).GetAwaiter().GetResult();
        if (db.Sync.AsNoTracking().Select(s => (Guid?)s.RootUnitId).FirstOrDefault() is not { } rootId) return [];
        var units = db.Units.AsNoTracking().Select(u => new { u.Id, u.Path }).ToList();
        if (units.FirstOrDefault(u => u.Id == rootId)?.Path is not { } rootPath) return [];

        var own = units.Where(u => UnitPaths.IsSelfOrBelow(u.Path, rootPath));
        if (!scopes.Contains(AccessScope.Tenant))
        {
            var prefix = UnitScopes.Kind + ":";
            var granted = scopes.Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).Select(s => s[prefix.Length..]).ToHashSet(StringComparer.Ordinal);
            own = own.Where(u => UnitPaths.Ids(u.Path).Any(granted.Contains));
        }
        return [.. own.Select(u => u.Id)];
    }
}

/// <summary>
/// One row of <c>organization.units</c> and <c>organization.unit-paths</c>: a unit the caller may read. Its parent is
/// set only when the caller may read the parent too, so the top units the caller may read are the tree's roots.
/// </summary>
public sealed class UnitLookupRow
{
    public Guid Id { get; set; }
    public Guid? ParentId { get; set; }
    public string Path { get; set; } = "";
    public string? ParentPath { get; set; }
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string TypeKey { get; set; } = "";

    public static IQueryable<UnitLookupRow> Query(IServiceProvider services)
    {
        var readable = ReadableUnits.Of(services);
        var units = services.GetRequiredService<ReplicaDbContext>().Units.AsNoTracking();
        return units
            .Where(u => readable.Contains(u.Id))
            .Select(u => new UnitLookupRow
            {
                Id = u.Id,
                ParentId = u.ParentId != null && readable.Contains(u.ParentId.Value) ? u.ParentId : null,
                Path = u.Path,
                ParentPath = u.ParentId != null && readable.Contains(u.ParentId.Value)
                    ? units.Where(p => p.Id == u.ParentId).Select(p => p.Path).FirstOrDefault()
                    : null,
                NameEn = u.NameEn,
                NameAr = u.NameAr,
                TypeKey = u.TypeKey
            });
    }
}

/// <summary>One row of <c>organization.people</c>: a person and their primary (else oldest) current membership.</summary>
public sealed class PeopleLookupRow
{
    public string UserId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public Guid Unit { get; set; }

    /// <summary>The unit's path: <c>startsWith</c> a unit's path selects it and the units below it.</summary>
    public string UnitTree { get; set; } = "";

    public string? UnitName { get; set; }
    public string? UnitNameAr { get; set; }
    public string? Position { get; set; }
    public string? PositionName { get; set; }
    public string? PositionNameAr { get; set; }

    /// <summary>The rows the caller may see: the people of the units the caller may read (<see cref="ReadableUnits"/>).</summary>
    public static IQueryable<PeopleLookupRow> Query(IServiceProvider services)
    {
        var db = services.GetRequiredService<ReplicaDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var readable = ReadableUnits.Of(services);

        var current = db.Memberships.AsNoTracking()
            .Where(m => m.Subject != "" && m.From <= now && (m.To == null || m.To > now) && readable.Contains(m.UnitId));

        var units = db.Units.AsNoTracking();
        var positions = db.Positions.AsNoTracking();
        return db.Persons.AsNoTracking()
            .Where(p => p.Subject != "" && current.Any(m => m.PersonId == p.Id))
            .Select(p => new
            {
                p.Subject,
                p.DisplayName,
                UnitId = current.Where(m => m.PersonId == p.Id).OrderByDescending(m => m.Primary).ThenBy(m => m.From).Select(m => m.UnitId).FirstOrDefault(),
                PositionKey = current.Where(m => m.PersonId == p.Id).OrderByDescending(m => m.Primary).ThenBy(m => m.From).Select(m => m.PositionKey).FirstOrDefault()
            })
            .Select(x => new PeopleLookupRow
            {
                UserId = x.Subject,
                DisplayName = x.DisplayName,
                Unit = x.UnitId,
                UnitTree = units.Where(u => u.Id == x.UnitId).Select(u => u.Path).FirstOrDefault() ?? "",
                UnitName = units.Where(u => u.Id == x.UnitId).Select(u => u.NameEn).FirstOrDefault(),
                UnitNameAr = units.Where(u => u.Id == x.UnitId).Select(u => u.NameAr).FirstOrDefault(),
                Position = x.PositionKey,
                PositionName = positions.Where(pos => pos.Key == x.PositionKey).Select(pos => pos.NameEn).FirstOrDefault(),
                PositionNameAr = positions.Where(pos => pos.Key == x.PositionKey).Select(pos => pos.NameAr).FirstOrDefault()
            });
    }
}
