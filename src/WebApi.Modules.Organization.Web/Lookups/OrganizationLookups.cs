using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts.Lookups;
using soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;

namespace soft.square.net.WebApi.Modules.Organization.Web.Lookups;

/// <summary>
/// The module's lookups (<c>GET /api/organization/lookups/{name}</c>), from the current tenant's replica.
/// <list type="bullet">
/// <item><c>organization.people</c>: the tenant's people with a current membership, once each. Key = the user id (the
/// person's subject, what a user field stores), text = the display name, columns = the unit and position of their
/// primary membership (else the oldest current one). Filters <c>unit</c> (eq: that membership's unit), <c>unitTree</c>
/// (startsWith a unit's path, from <c>/api/organization/local/units</c>: that unit and the units below it) and
/// <c>position</c> (eq: a position key). Needs <c>org.read</c>; only the units the caller may read are listed. No email
/// addresses: the Organization user picker (<c>/api/organization/local/people/search</c>) adds them through the
/// platform's member search, which decides who may see them.</item>
/// </list>
/// </summary>
public sealed class OrganizationLookups : ILookupModule
{
    public const string People = "people";

    public void Register(ILookupBuilder lookups) =>
        lookups.For<PeopleLookupRow>(People)
            .Label("People", "The organization's people in this tenant (their user ids), with their unit and position.")
            .Permission(OrganizationPermissions.Read)
            .Source(PeopleLookupRow.Query)
            .Key(r => r.UserId)
            .Text(r => r.DisplayName)
            .SearchOn(nameof(PeopleLookupRow.DisplayName))
            .FilterOn(nameof(PeopleLookupRow.Unit), "Unit")
            .FilterOn(nameof(PeopleLookupRow.UnitTree), "Unit and sub-units")
            .FilterOn(nameof(PeopleLookupRow.Position), "Position")
            .Columns(nameof(PeopleLookupRow.UnitName), nameof(PeopleLookupRow.UnitNameAr), nameof(PeopleLookupRow.Position),
                nameof(PeopleLookupRow.PositionName), nameof(PeopleLookupRow.PositionNameAr));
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

    /// <summary>
    /// The rows the caller may see: the people of the units they hold <c>org.read</c> on (or below them), or of every
    /// unit with a tenant-wide grant. The lookup's source is synchronous, so the caller's scopes (cached by the host)
    /// and the tenant's unit paths are read synchronously here.
    /// </summary>
    public static IQueryable<PeopleLookupRow> Query(IServiceProvider services)
    {
        var db = services.GetRequiredService<ReplicaDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var scopes = services.GetRequiredService<IAccessScopes>().ScopesAsync(OrganizationPermissions.Read).GetAwaiter().GetResult();

        var current = db.Memberships.AsNoTracking().Where(m => m.Subject != "" && m.From <= now && (m.To == null || m.To > now));
        if (!scopes.Contains(AccessScope.Tenant))
        {
            var prefix = UnitScopes.Kind + ":";
            var granted = scopes.Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).Select(s => s[prefix.Length..]).ToHashSet(StringComparer.Ordinal);
            var readable = db.Units.AsNoTracking().Select(u => new { u.Id, u.Path }).ToList()
                .Where(u => UnitPaths.Ids(u.Path).Any(granted.Contains)).Select(u => u.Id).ToList();
            current = current.Where(m => readable.Contains(m.UnitId));
        }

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
