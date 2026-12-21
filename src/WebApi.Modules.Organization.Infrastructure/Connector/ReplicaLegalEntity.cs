using Microsoft.EntityFrameworkCore;
using soft.square.net.Organization.Contracts;

namespace soft.square.net.WebApi.Modules.Organization.Infrastructure.Connector;

/// <summary>
/// <see cref="ILegalEntityReader"/> over the tenant's replica: the record the last <c>org.legal-entity-changed.v1</c> event
/// left, the empty record (version 0) while the tenant has none, and null when the tenant has no replica binding (it was
/// not created from an org's seed).
/// </summary>
public sealed class ReplicaLegalEntityReader(ReplicaDbContext db) : ILegalEntityReader
{
    public async Task<LegalEntityDto?> GetAsync(CancellationToken ct = default)
    {
        if (await db.Sync.AsNoTracking().FirstOrDefaultAsync(ct) is not { SeedId.Length: > 0 } state) return null;
        var row = await db.LegalEntity.AsNoTracking().FirstOrDefaultAsync(e => e.SeedId == state.SeedId, ct);
        return row is null ? LegalEntityDto.Empty(state.SeedId, state.OrgId) : ToDto(row);
    }

    internal static LegalEntityDto ToDto(LegalEntityReplica e) =>
        new(e.SeedId, e.OrgId, e.LegalNameAr, e.LegalNameEn, e.DisplayNameAr, e.DisplayNameEn, e.RegistrationNumber, e.TaxId, e.CountryCode, e.Address,
            [.. e.Domains.Select(d => new LegalEntityDomainDto(d, d == e.PrimaryDomain))], e.ResponsibleUnitId, e.ResponsiblePersonId,
            e.ResolvedPersonId is { } person ? new ResponsiblePersonDto(person, e.ResponsiblePersonName ?? "", e.ResolvedUnitId, e.ResolvedIsOverride) : null,
            e.ContactEmail, e.ContactPhone, e.PrivacyPolicyUrl, e.TermsUrl, e.DataDeletionUrl, e.Version, e.UpdatedAt, e.UpdatedBy, e.SignerUnitId,
            e.SignerJson is null ? null : System.Text.Json.JsonSerializer.Deserialize<SignerDto>(e.SignerJson, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
}
