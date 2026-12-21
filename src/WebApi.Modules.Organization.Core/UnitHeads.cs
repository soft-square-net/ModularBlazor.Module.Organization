namespace soft.square.net.WebApi.Modules.Organization.Core;

/// <summary>
/// Who heads a unit: of its current memberships, the one with the most senior position (<c>head</c>, then
/// <c>manager</c>, then <c>unit-admin</c>; a position of another key does not make a head), the primary one first, then the
/// one who has held it longest, then by person id (so it is always the same person).
/// </summary>
public static class UnitHeads
{
    /// <summary>The position keys that make a head, most senior first.</summary>
    public static IReadOnlyList<string> PositionKeys { get; } = ["head", PositionAggregate.PositionDefinition.ManagerKey, PositionAggregate.PositionDefinition.UnitAdminKey];

    public readonly record struct Candidate(Guid PersonId, string? PositionKey, DateTimeOffset From, DateTimeOffset? To, bool Primary);

    /// <summary>The person id of the head of the unit those <paramref name="memberships"/> belong to, or null.</summary>
    public static Guid? Pick(IEnumerable<Candidate> memberships, DateTimeOffset now) => PickCandidate(memberships, now)?.PersonId;

    /// <summary>The membership that makes the head (see <see cref="Pick"/>): the person and the position they head by.</summary>
    public static Candidate? PickCandidate(IEnumerable<Candidate> memberships, DateTimeOffset now)
    {
        var heads = memberships
            .Where(m => m.From <= now && (m.To is null || now < m.To) && m.PositionKey is not null && PositionKeys.Contains(m.PositionKey, StringComparer.Ordinal))
            .OrderBy(m => PositionKeys.ToList().IndexOf(m.PositionKey!))
            .ThenByDescending(m => m.Primary)
            .ThenBy(m => m.From)
            .ThenBy(m => m.PersonId)
            .ToList();
        return heads.Count == 0 ? null : heads[0];
    }
}
