namespace soft.square.net.WebApi.Modules.Organization.UseCases.Local;

// The Organization user picker's list: the tenant's people with a current membership, each once, from the replica.
// Only the units the caller may read are searched (org.read on the unit or above it, or tenant-wide), as for a unit's
// members. Whether a person is a member of the tenant (active or suspended) and their email address come from the
// platform's member search (IUserSearch), so the WebApi's rule for addresses (users.email.read) decides, never this module.

/// <summary>What the replica is asked for: a page of people, each once, ordered by name.</summary>
/// <param name="UnitIds">The units to search; null: every unit of the tenant.</param>
/// <param name="Now">Memberships current at this time (<c>From &lt;= now &lt; To</c>) count.</param>
public sealed record PeopleFilter(IReadOnlyCollection<Guid>? UnitIds, string? PositionKey, string? Q, int Skip, int Take, DateTimeOffset Now);

/// <summary>One person, with the membership shown for them (primary first, then the oldest, among those that matched).</summary>
public sealed record PersonRow(
    string Subject, string DisplayName, Guid UnitId, string UnitNameEn, string UnitNameAr,
    string? PositionKey, string? PositionNameEn, string? PositionNameAr);

/// <summary>The tenant's people, from the replica (the Infrastructure implements it).</summary>
public interface IPeopleDirectory
{
    /// <returns>Up to <see cref="PeopleFilter.Take"/> people, and whether more follow.</returns>
    Task<(IReadOnlyList<PersonRow> Rows, bool HasMore)> SearchAsync(PeopleFilter filter, CancellationToken ct = default);

    /// <summary>The positions of the tenant's org, by English name.</summary>
    Task<IReadOnlyList<LocalPositionDto>> PositionsAsync(CancellationToken ct = default);
}

public sealed record ListLocalPositionsQuery : IQuery<Result<IReadOnlyList<LocalPositionDto>>>;

public sealed class ListLocalPositionsHandler(IPeopleDirectory people, IAccessScopes access) : IQueryHandler<ListLocalPositionsQuery, Result<IReadOnlyList<LocalPositionDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LocalPositionDto>>> Handle(ListLocalPositionsQuery query, CancellationToken ct) =>
        await access.HasPermissionAsync(OrganizationPermissions.Read, ct)
            ? Result.Success(await people.PositionsAsync(ct))
            : Result.Forbidden($"Listing the organization's positions needs {OrganizationPermissions.Read}.");
}

public sealed record SearchLocalPeopleQuery(LocalPeopleRequest Request) : IQuery<Result<LocalPeoplePage>>;

public sealed class SearchLocalPeopleHandler(IUnitDirectory units, IPeopleDirectory people, IAccessScopes access, IUserSearch users, TimeProvider clock)
    : IQueryHandler<SearchLocalPeopleQuery, Result<LocalPeoplePage>>
{
    private const string UnitScopePrefix = UnitScopes.Kind + ":";

    public async ValueTask<Result<LocalPeoplePage>> Handle(SearchLocalPeopleQuery query, CancellationToken ct)
    {
        var request = query.Request;
        if (request.Take is < 1 or > LocalPeopleRequest.MaxTake)
            return Result.Invalid(new ValidationError(nameof(request.Take), $"take must be 1 to {LocalPeopleRequest.MaxTake}."));
        if (request.Skip < 0) return Result.Invalid(new ValidationError(nameof(request.Skip), "skip must not be negative."));
        var q = request.Q?.Trim();
        if (q is { Length: > LocalPeopleRequest.MaxQueryLength })
            return Result.Invalid(new ValidationError(nameof(request.Q), $"The search text has more than {LocalPeopleRequest.MaxQueryLength} characters."));

        var scopes = await access.ScopesAsync(OrganizationPermissions.Read, ct);
        if (scopes.Count == 0) return Result.Forbidden($"Listing the organization's people needs {OrganizationPermissions.Read}.");
        var tenantWide = scopes.Contains(AccessScope.Tenant);
        var granted = scopes.Where(s => s.StartsWith(UnitScopePrefix, StringComparison.Ordinal)).Select(s => s[UnitScopePrefix.Length..]).ToHashSet(StringComparer.Ordinal);

        var tenantUnits = (await units.ListAsync(ct)).Where(u => u.InTenant).ToList();
        var readable = tenantUnits.Where(u => tenantWide || UnitPaths.Ids(u.Path).Any(granted.Contains)).ToList();

        IReadOnlyCollection<Guid>? unitIds;
        if (request.UnitId is { } unitId)
        {
            var target = tenantUnits.FirstOrDefault(u => u.Id == unitId);
            if (target is null) return Result.NotFound($"This tenant has no unit {unitId}.");
            var chosen = readable.Where(u => u.Id == unitId || (request.IncludeSubUnits && UnitPaths.IsSelfOrBelow(u.Path, target.Path))).ToList();
            if (chosen.Count == 0)
                return Result.Forbidden($"Reading the members of this unit needs {OrganizationPermissions.Read} on it or above it.");
            unitIds = [.. chosen.Select(u => u.Id)];
        }
        else
        {
            unitIds = tenantWide ? null : [.. readable.Select(u => u.Id)];
        }
        if (unitIds is { Count: 0 }) return new LocalPeoplePage([], false, false);

        var position = string.IsNullOrWhiteSpace(request.PositionKey) ? null : request.PositionKey.Trim();
        var (rows, hasMore) = await people.SearchAsync(
            new PeopleFilter(unitIds, position, string.IsNullOrEmpty(q) ? null : q, request.Skip, request.Take, clock.GetUtcNow()), ct);
        if (rows.Count == 0) return new LocalPeoplePage([], hasMore, false);

        UserSearchPage members;
        try
        {
            members = await users.SearchAsync(new UserSearchRequest(Take: UserSearchRequest.MaxTake, Ids: [.. rows.Select(r => r.Subject).Distinct(StringComparer.Ordinal)]), ct);
        }
        catch (UserNamesUnavailableException e)
        {
            return Result.Unavailable($"The members of the tenant could not be read: {e.Message}");
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Forbidden("Only active members of the tenant may list its people.");
        }

        var known = members.Items.GroupBy(m => m.UserId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var items = rows.Select(r =>
        {
            var member = known.GetValueOrDefault(r.Subject);
            var status = member is null ? LocalPersonStatus.NoAccount
                : string.Equals(member.Status, UserStatuses.Suspended, StringComparison.OrdinalIgnoreCase) ? LocalPersonStatus.Suspended
                : LocalPersonStatus.Active;
            // The account owns the display name (the identity service); the replica's copy is for people without one here.
            var name = member?.DisplayName is { Length: > 0 } account ? account : r.DisplayName;
            return new LocalPersonDto(r.Subject, name, members.EmailsIncluded ? member?.Email : null, status,
                r.UnitId, r.UnitNameEn, r.UnitNameAr, r.PositionKey, r.PositionNameEn, r.PositionNameAr);
        }).ToList();
        return new LocalPeoplePage(items, hasMore, members.EmailsIncluded);
    }
}
