using soft.square.net.WebApi.Modules.Organization.Client;

namespace soft.square.net.Module.Organization.Model;

/// <summary>How the seeds page shows a seed's state: the words (keys of the module's texts) and a tone for the chip.</summary>
public static class SeedView
{
    /// <summary>"success", "warning", "error" or "info".</summary>
    public static string Tone(SeedState state) => state switch
    {
        SeedState.Provisioned => "success",
        SeedState.Adjusted => "warning",
        SeedState.Rejected or SeedState.Failed => "error",
        _ => "info",
    };

    public static string Text(SeedState state) => state switch
    {
        SeedState.Requested => "Requested",
        SeedState.Provisioning => "Provisioning",
        SeedState.Provisioned => "Provisioned",
        SeedState.Adjusted => "Adjusted",
        SeedState.Rejected => "Rejected",
        SeedState.Failed => "Failed",
        _ => state.ToString(),
    };

    /// <summary>The host has not reported on the seed's current version yet (it was edited since its last report).</summary>
    public static bool Pending(TenantSeedDto seed) => seed.ReportedVersion is not { } reported || reported < seed.Version;

    /// <summary>The host placed the tenant somewhere other than requested.</summary>
    public static bool Moved(TenantSeedDto seed) =>
        seed.ActualPlacement is { } actual
        && (!string.Equals(actual.DatabaseServer, seed.DatabaseServer, StringComparison.Ordinal)
            || !string.Equals(actual.DatabaseName, seed.DatabaseName, StringComparison.Ordinal));

    /// <summary>The status history, newest first.</summary>
    public static IReadOnlyList<SeedStatusEntryDto> History(TenantSeedDto seed) =>
        [.. (seed.History ?? []).OrderByDescending(h => h.At).ThenByDescending(h => h.Version)];

    public static string Placement(PlacementDto? placement) =>
        placement is null ? "" : $"{placement.DatabaseServer} / {placement.DatabaseName}";
}

/// <summary>A tenant link: its states (words, tones, where each may go next), its capabilities and settings.</summary>
public static class LinkView
{
    public static readonly TenantLinkState[] States = [TenantLinkState.Requested, TenantLinkState.Active, TenantLinkState.Declined, TenantLinkState.Revoked];

    public static string Text(TenantLinkState state) => state switch
    {
        TenantLinkState.Requested => "Requested",
        TenantLinkState.Active => "Active",
        TenantLinkState.Declined => "Declined",
        TenantLinkState.Revoked => "Revoked",
        _ => state.ToString(),
    };

    public static string Tone(TenantLinkState state) => state switch
    {
        TenantLinkState.Active => "success",
        TenantLinkState.Declined or TenantLinkState.Revoked => "error",
        _ => "info",
    };

    /// <summary>Requested → Active | Declined; Active → Revoked; the others are final.</summary>
    public static IReadOnlyList<TenantLinkState> Next(TenantLinkState state) => state switch
    {
        TenantLinkState.Requested => [TenantLinkState.Active, TenantLinkState.Declined],
        TenantLinkState.Active => [TenantLinkState.Revoked],
        _ => [],
    };

    /// <summary>The capability ids a link can carry (the same words as <c>LinkCapabilities</c> in Organization.Contracts).</summary>
    public const string ArchiveDeposit = "archive.deposit";
    public const string ArchiveRead = "archive.read";
    public static readonly string[] Capabilities = [ArchiveDeposit, ArchiveRead];

    /// <summary>The text key of a capability (translated in ar.json); an unknown id shows as it is.</summary>
    public static string CapabilityText(string capability) => capability switch
    {
        ArchiveDeposit => "Deposit into the archive",
        ArchiveRead => "Read from the archive",
        _ => capability,
    };

    /// <summary>The default visibilities (the same words as <c>LinkVisibility</c>).</summary>
    public static readonly string[] Visibilities = ["owner", "publications", "organization"];

    public static string VisibilityText(string? visibility) => visibility switch
    {
        "owner" => "Owner only",
        "publications" => "Chosen publications",
        "organization" => "The whole organization",
        _ => "Not set",
    };

    public const long Gigabyte = 1024L * 1024 * 1024;

    /// <summary>A quota in bytes as whole gigabytes for the form (rounded up; null or zero: none).</summary>
    public static decimal? QuotaGb(long? bytes) => bytes is > 0 ? Math.Ceiling((decimal)bytes.Value / Gigabyte) : null;

    public static long? QuotaBytes(decimal? gb) => gb is > 0 ? (long)(gb.Value * Gigabyte) : null;

    /// <summary>The to side decides a Requested link; an Active one can be changed.</summary>
    public static bool CanChange(TenantLinkState state) => state is TenantLinkState.Requested or TenantLinkState.Active;
}
