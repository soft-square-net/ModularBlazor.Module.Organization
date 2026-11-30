using Microsoft.EntityFrameworkCore;
using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.UseCases.Local;

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;

/// <summary>
/// <see cref="IPeopleDirectory"/> from the current tenant's replica: the people with a current membership of the given
/// units (the replica holds the memberships of the tenant's own units only), each once, by name.
/// </summary>
public sealed class ReplicaPeopleDirectory(ReplicaDbContext db) : IPeopleDirectory
{
    public async Task<(IReadOnlyList<PersonRow> Rows, bool HasMore)> SearchAsync(PeopleFilter filter, CancellationToken ct = default)
    {
        var memberships = db.Memberships.AsNoTracking().Where(m => m.Subject != "");
        if (filter.UnitIds is { } unitIds)
        {
            var ids = unitIds.Distinct().ToList();
            memberships = memberships.Where(m => ids.Contains(m.UnitId));
        }
        if (filter.PositionKey is { } key) memberships = memberships.Where(m => m.PositionKey == key);

        // The times are compared here, as everywhere in the replica (ReplicaUnitMemberships): the same on every engine.
        var candidates = await memberships
            .Select(m => new Candidate(m.PersonId, m.UnitId, m.PositionKey, m.From, m.To, m.Primary))
            .ToListAsync(ct);
        var current = candidates.Where(m => m.From <= filter.Now && (m.To is not { } to || filter.Now < to))
            .GroupBy(m => m.PersonId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.Primary).ThenBy(m => m.From).First());
        if (current.Count == 0) return ([], false);

        var personIds = current.Keys.ToList();
        var persons = db.Persons.AsNoTracking().Where(p => personIds.Contains(p.Id) && p.Subject != "");
        if (filter.Q is { Length: > 0 } q)
        {
            var term = q.ToLowerInvariant();
            persons = persons.Where(p => p.DisplayName.ToLower().Contains(term));
        }
        var page = await persons.OrderBy(p => p.DisplayName).ThenBy(p => p.Subject)
            .Skip(filter.Skip).Take(filter.Take + 1)
            .Select(p => new { p.Id, p.Subject, p.DisplayName })
            .ToListAsync(ct);
        var hasMore = page.Count > filter.Take;
        var shown = page.Take(filter.Take).ToList();

        var shownUnits = shown.Select(p => current[p.Id].UnitId).Distinct().ToList();
        var units = await db.Units.AsNoTracking().Where(u => shownUnits.Contains(u.Id))
            .Select(u => new { u.Id, u.NameEn, u.NameAr }).ToDictionaryAsync(u => u.Id, ct);
        var keys = shown.Select(p => current[p.Id].PositionKey).OfType<string>().Distinct().ToList();
        var positions = keys.Count == 0
            ? []
            : (await db.Positions.AsNoTracking().Where(p => keys.Contains(p.Key)).Select(p => new { p.Key, p.NameEn, p.NameAr }).ToListAsync(ct))
                .GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First());

        // A subject is the user id: two person rows with one subject (another issuer) are one user to a user field.
        var rows = shown.DistinctBy(p => p.Subject).Select(p =>
        {
            var m = current[p.Id];
            var unit = units.GetValueOrDefault(m.UnitId);
            var position = m.PositionKey is null ? null : positions.GetValueOrDefault(m.PositionKey);
            return new PersonRow(p.Subject, p.DisplayName, m.UnitId, unit?.NameEn ?? "", unit?.NameAr ?? "",
                m.PositionKey, position?.NameEn, position?.NameAr);
        }).ToList();
        return (rows, hasMore);
    }

    public async Task<IReadOnlyList<LocalPositionDto>> PositionsAsync(CancellationToken ct = default) =>
        await db.Positions.AsNoTracking().OrderBy(p => p.NameEn).ThenBy(p => p.Key)
            .Select(p => new LocalPositionDto(p.Key, p.NameEn, p.NameAr)).ToListAsync(ct);

    private sealed record Candidate(Guid PersonId, Guid UnitId, string? PositionKey, DateTimeOffset From, DateTimeOffset? To, bool Primary);
}
