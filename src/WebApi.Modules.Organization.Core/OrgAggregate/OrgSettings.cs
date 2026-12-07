namespace soft.square.net.WebApi.Modules.Organization.Core.OrgAggregate;

/// <summary>
/// An org's settings: limits and defaults its customer admins may change. One group, stored with the org, so new
/// settings join it rather than the org itself (the model for per-module settings in other modules).
/// </summary>
public sealed class OrgSettings
{
    public const int DefaultMaxPositionPermissions = 100;
    public const int MinMaxPositionPermissions = 1;
    public const int MaxMaxPositionPermissions = 500;

    private OrgSettings() { } // EF Core

    /// <summary>The most permissions one position may give.</summary>
    public int MaxPositionPermissions { get; private set; } = DefaultMaxPositionPermissions;

    public static OrgSettings Default => new();

    public static OrgSettings Create(int maxPositionPermissions)
    {
        if (maxPositionPermissions is < MinMaxPositionPermissions or > MaxMaxPositionPermissions)
            throw new DomainException(
                $"The most permissions a position may give is between {MinMaxPositionPermissions} and {MaxMaxPositionPermissions}.");
        return new() { MaxPositionPermissions = maxPositionPermissions };
    }
}
