namespace soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;

public sealed class LegalEntityOfSeedSpec : SingleResultSpecification<LegalEntity>
{
    public LegalEntityOfSeedSpec(string seedId) => Query.Where(e => e.Id == seedId);
}

/// <summary>A seed's audit trail, newest first.</summary>
public sealed class LegalEntityAuditSpec : Specification<LegalEntityAuditEntry>
{
    public LegalEntityAuditSpec(string seedId, int take)
    {
        Query.Where(a => a.SeedId == seedId).OrderByDescending(a => a.Version);
        Query.Take(take);
    }
}
