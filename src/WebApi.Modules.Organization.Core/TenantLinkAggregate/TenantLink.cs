namespace soft.square.net.WebApi.Modules.Organization.Core.TenantLinkAggregate;

/// <summary>
/// A link between two sibling tenants of an org: a unit of one tenant (the "from" side, which asks) connects to a unit
/// of another (the "to" side, which decides). States: Requested → Active | Declined, Active → Revoked. While it is
/// Active, <see cref="Capabilities"/> say what the from tenant may do with the to tenant (see
/// <see cref="LinkCapabilities"/>, e.g. deposit into and read from its archive), and
/// <see cref="DefaultVisibility"/> and <see cref="CollectionQuotaBytes"/> are optional settings for it. Revoking a link
/// ends what it allowed at once; it never deletes it.
/// </summary>
public sealed class TenantLink : AggregateRoot<Guid>
{
    private TenantLink() { } // EF Core

    public Guid OrgId { get; private set; }
    public string FromSeedId { get; private set; } = "";
    public Guid FromUnitId { get; private set; }
    public string ToSeedId { get; private set; } = "";
    public Guid ToUnitId { get; private set; }
    public TenantLinkState State { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>What the link lets the from tenant do (ids of <see cref="LinkCapabilities"/>); nothing is allowed unless the link is Active.</summary>
    public List<string> Capabilities { get; private set; } = [];

    /// <summary>The default visibility of what the from tenant deposits (<see cref="LinkVisibility"/>), or null: the receiving module decides.</summary>
    public string? DefaultVisibility { get; private set; }

    /// <summary>A quota in bytes for the from tenant's collection at the to tenant, or null: none.</summary>
    public long? CollectionQuotaBytes { get; private set; }

    public bool Allows(string capability) => State == TenantLinkState.Active && Capabilities.Contains(capability, StringComparer.Ordinal);

    public static TenantLink Request(Guid orgId, string fromSeedId, Guid fromUnitId, string toSeedId, Guid toUnitId, DateTimeOffset now,
        IEnumerable<string>? capabilities = null, LinkSettings? settings = null)
    {
        if (string.Equals(fromSeedId, toSeedId, StringComparison.Ordinal)) throw new DomainException("A link joins two different tenants.");
        var link = new TenantLink
        {
            Id = Guid.CreateVersion7(),
            OrgId = orgId,
            FromSeedId = Rules.Required(fromSeedId, "The source tenant's seed", TenantSeedAggregate.TenantSeed.IdMaxLength),
            FromUnitId = fromUnitId,
            ToSeedId = Rules.Required(toSeedId, "The target tenant's seed", TenantSeedAggregate.TenantSeed.IdMaxLength),
            ToUnitId = toUnitId,
            State = TenantLinkState.Requested,
            RequestedAt = now
        };
        link.SetTerms(capabilities ?? [], settings);
        return link;
    }

    /// <summary>
    /// The to side accepts. <paramref name="capabilities"/> may narrow what was asked for (never widen it); null accepts
    /// it as asked. <paramref name="settings"/> null keeps the requested ones.
    /// </summary>
    public void Accept(DateTimeOffset now, IEnumerable<string>? capabilities = null, LinkSettings? settings = null)
    {
        if (State != TenantLinkState.Requested) throw new DomainException($"Only a requested link can be accepted or declined; this one is {State}.");
        if (capabilities is not null)
        {
            var narrowed = capabilities.ToList();
            var extra = narrowed.Except(Capabilities, StringComparer.Ordinal).ToList();
            if (extra.Count > 0) throw new DomainException($"A link can be accepted with fewer capabilities than asked for, not more: {string.Join(", ", extra)}.");
            SetTerms(narrowed, settings ?? CurrentSettings());
        }
        else if (settings is not null) SetTerms(Capabilities, settings);
        Decide(TenantLinkState.Active, now);
    }

    /// <summary>Changes what a Requested or Active link allows, and its settings (the to side's decision).</summary>
    public void Change(IEnumerable<string> capabilities, LinkSettings? settings)
    {
        if (State is not (TenantLinkState.Requested or TenantLinkState.Active)) throw new DomainException($"Only a requested or active link can be changed; this one is {State}.");
        SetTerms(capabilities, settings);
    }

    private LinkSettings CurrentSettings() => new(DefaultVisibility, CollectionQuotaBytes);

    private void SetTerms(IEnumerable<string> capabilities, LinkSettings? settings)
    {
        var list = capabilities.Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        var unknown = list.Where(c => !LinkCapabilities.IsKnown(c)).ToList();
        if (unknown.Count > 0) throw new DomainException($"Unknown link capabilities: {string.Join(", ", unknown)}. Known: {string.Join(", ", LinkCapabilities.All)}.");
        var visibility = string.IsNullOrWhiteSpace(settings?.DefaultVisibility) ? null : settings!.DefaultVisibility!.Trim();
        if (visibility is not null && !LinkVisibility.IsKnown(visibility)) throw new DomainException($"Unknown default visibility '{visibility}'. Known: {string.Join(", ", LinkVisibility.All)}.");
        if (settings?.CollectionQuotaBytes is < 0) throw new DomainException("The collection quota cannot be negative.");
        Capabilities = list;
        DefaultVisibility = visibility;
        CollectionQuotaBytes = settings?.CollectionQuotaBytes;
    }

    public void Decline(DateTimeOffset now) => Decide(TenantLinkState.Declined, now);

    public void Revoke(DateTimeOffset now)
    {
        if (State != TenantLinkState.Active) throw new DomainException($"Only an active link can be revoked; this one is {State}.");
        State = TenantLinkState.Revoked;
        RevokedAt = now;
    }

    private void Decide(TenantLinkState state, DateTimeOffset now)
    {
        if (State != TenantLinkState.Requested) throw new DomainException($"Only a requested link can be accepted or declined; this one is {State}.");
        State = state;
        DecidedAt = now;
    }
}
