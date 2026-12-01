namespace soft.square.net.Organization.Contracts;

/// <summary>
/// The body of <c>POST /api/organization/local/people/search</c> (<see cref="LocalRoutes.PeopleSearch"/>): the tenant's
/// people with a current membership, for the Organization user picker. Each person is listed once.
/// </summary>
/// <param name="Q">Part of the display name.</param>
/// <param name="UnitId">Only people with a current membership of this unit (of the tenant).</param>
/// <param name="IncludeSubUnits">With <paramref name="UnitId"/>: also the units below it.</param>
/// <param name="PositionKey">Only memberships with this position (e.g. "editor").</param>
public sealed record LocalPeopleRequest(
    string? Q = null, Guid? UnitId = null, bool IncludeSubUnits = false, string? PositionKey = null, int Skip = 0, int Take = 20)
{
    public const int MaxTake = 50;
    public const int MaxQueryLength = 100;
}

/// <summary>One person of the tenant, as the Organization user picker lists them.</summary>
/// <param name="UserId">The user id (the token's <c>sub</c>): what a user field stores.</param>
/// <param name="Email">
/// Only when the caller may see addresses (<c>users.email.read</c>): the platform's member search decides, never this
/// module.
/// </param>
/// <param name="Status">
/// <see cref="LocalPersonStatus.Active"/>, <see cref="LocalPersonStatus.Suspended"/> (a member of the tenant who was
/// suspended) or <see cref="LocalPersonStatus.NoAccount"/> (in the org, but not a member of this tenant: not pickable).
/// </param>
/// <param name="UnitId">The membership shown for them: the primary one among those that matched, else the oldest.</param>
public sealed record LocalPersonDto(
    string UserId, string DisplayName, string? Email, string Status, Guid UnitId, string UnitNameEn, string UnitNameAr,
    string? PositionKey, string? PositionNameEn, string? PositionNameAr);

/// <param name="EmailsIncluded">The caller may see addresses, and the answer has them.</param>
public sealed record LocalPeoplePage(IReadOnlyList<LocalPersonDto> Items, bool HasMore, bool EmailsIncluded);

/// <summary>A position of the tenant's org, for the user picker's position filter.</summary>
public sealed record LocalPositionDto(string Key, string NameEn, string NameAr);

public static class LocalPersonStatus
{
    public const string Active = "Active";
    public const string Suspended = "Suspended";
    public const string NoAccount = "NoAccount";
}
