using System.Text.Json;

namespace soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;

/// <summary>
/// A tenant's legal entity: the one record per tenant seed (its <see cref="AggregateRoot{TId}.Id"/> is the seed id) of who
/// runs the site in law. Every field is optional, so a tenant that never filled it in simply has no row; the first save
/// creates it at <see cref="Version"/> 1. Each save validates every text (lengths, email, domain, country, URLs), keeps the
/// responsible person's name as it was then, and returns what changed for the audit (<see cref="LegalEntityAuditEntry"/>).
/// </summary>
public sealed class LegalEntity : AggregateRoot<string>
{
    public const int IdMaxLength = TenantSeedAggregate.TenantSeed.IdMaxLength;
    public const int NameMaxLength = Rules.NameMaxLength;
    public const int NumberMaxLength = Rules.ItemMaxLength;
    public const int MaxDomains = 20;

    private LegalEntity() { } // EF Core

    public Guid OrgId { get; private set; }
    public string? LegalNameAr { get; private set; }
    public string? LegalNameEn { get; private set; }
    public string? DisplayNameAr { get; private set; }
    public string? DisplayNameEn { get; private set; }
    public string? RegistrationNumber { get; private set; }
    public string? TaxId { get; private set; }
    public string? CountryCode { get; private set; }
    public string? Address { get; private set; }

    /// <summary>The tenant's domains, lowercase, in the order saved.</summary>
    public List<string> Domains { get; private set; } = [];

    /// <summary>The primary domain: one of <see cref="Domains"/>; null while there are none.</summary>
    public string? PrimaryDomain { get; private set; }


    /// <summary>The unit whose head is responsible; null is the org's root unit.</summary>
    public Guid? ResponsibleUnitId { get; private set; }

    /// <summary>A person chosen instead of the unit's head; null follows the head.</summary>
    public Guid? ResponsiblePersonId { get; private set; }

    /// <summary>The responsible person as of the last save (the head, or the override): what the tenant's replica shows.</summary>
    public Guid? ResolvedPersonId { get; private set; }
    public string? ResolvedPersonName { get; private set; }
    public Guid? ResolvedUnitId { get; private set; }
    public bool ResolvedIsOverride { get; private set; }

    /// <summary>The unit whose head signs the platform apps' developer terms; null finds the org's Development unit.</summary>
    public Guid? SignerUnitId { get; private set; }

    /// <summary>The signer as of the last save (a <see cref="SignerDto"/> as JSON): what the tenant's replica shows; null when none.</summary>
    public string? SignerJson { get; private set; }

    public string? ContactEmail { get; private set; }
    public string? ContactPhone { get; private set; }
    public string? PrivacyPolicyUrl { get; private set; }
    public string? TermsUrl { get; private set; }
    public string? DataDeletionUrl { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public string UpdatedByIssuer { get; private set; } = "";
    public string UpdatedBySubject { get; private set; } = "";

    /// <summary>1 at the first save, plus one for every save that changed something; a concurrency token.</summary>
    public int Version { get; private set; }

    /// <summary>The responsible person a save resolved (see <see cref="Apply"/>).</summary>
    public sealed record Resolved(Guid PersonId, string DisplayName, Guid? UnitId, bool IsOverride);

    /// <summary>
    /// Saves <paramref name="request"/> over the record: <paramref name="entity"/> is null for the first save, and
    /// <paramref name="expectedVersion"/> is what the caller read (0 when there was no record). Returns the new record and
    /// the fields that changed; an unchanged request returns the record as it is, with no changes and no new version.
    /// </summary>
    public static (LegalEntity Entity, IReadOnlyList<LegalEntityFieldChange> Changes) Apply(
        LegalEntity? entity, Guid orgId, string seedId, UpdateLegalEntityRequest request, Resolved? responsible, SignerDto? signer, string issuer, string subject, DateTimeOffset now)
    {
        var current = entity?.Version ?? 0;
        if (request.Version != current)
            throw new DomainException($"The legal entity is at version {current}, not {request.Version}; reload it and try again.");

        var next = new LegalEntity
        {
            Id = Rules.Required(seedId, "The tenant's seed", IdMaxLength),
            OrgId = orgId,
            LegalNameAr = Rules.Optional(request.LegalNameAr, "The Arabic legal name", NameMaxLength),
            LegalNameEn = Rules.Optional(request.LegalNameEn, "The English legal name", NameMaxLength),
            DisplayNameAr = Rules.Optional(request.DisplayNameAr, "The Arabic display name", NameMaxLength),
            DisplayNameEn = Rules.Optional(request.DisplayNameEn, "The English display name", NameMaxLength),
            RegistrationNumber = Rules.Optional(request.RegistrationNumber, "The registration or licence number", NumberMaxLength),
            TaxId = Rules.Optional(request.TaxId, "The tax id", NumberMaxLength),
            CountryCode = Rules.CountryCode(request.CountryCode),
            Address = Rules.Optional(request.Address, "The address", Rules.AddressMaxLength),

            ResponsibleUnitId = request.ResponsibleUnitId,
            ResponsiblePersonId = request.ResponsiblePersonId,
            SignerUnitId = request.SignerUnitId,
            SignerJson = signer is null ? null : JsonSerializer.Serialize(signer, Web),
            ContactEmail = Rules.Email(request.ContactEmail, "The contact email"),
            ContactPhone = Rules.Phone(request.ContactPhone, "The contact phone"),
            PrivacyPolicyUrl = Rules.HttpsUrl(request.PrivacyPolicyUrl, "The privacy policy URL"),
            TermsUrl = Rules.HttpsUrl(request.TermsUrl, "The terms URL"),
            DataDeletionUrl = Rules.HttpsUrl(request.DataDeletionUrl, "The data-deletion URL")
        };

        (next.Domains, next.PrimaryDomain) = ParseDomains(request.Domains);

        var changes = Diff(entity, next);
        if (entity is not null && changes.Count == 0 && Same(entity, responsible, next.SignerJson)) return (entity, []);

        var target = entity ?? new LegalEntity { Id = next.Id, OrgId = orgId, CreatedAt = now };
        target.CopyFrom(next);
        target.ResolvedPersonId = responsible?.PersonId;
        target.ResolvedPersonName = responsible?.DisplayName;
        target.ResolvedUnitId = responsible?.UnitId;
        target.ResolvedIsOverride = responsible?.IsOverride ?? false;
        target.SignerJson = next.SignerJson;
        target.UpdatedAt = now;
        target.UpdatedByIssuer = Rules.Required(issuer, "The caller's issuer", Rules.IdentityMaxLength);
        target.UpdatedBySubject = Rules.Required(subject, "The caller's subject", Rules.SubjectMaxLength);
        target.Version = current + 1;
        return (target, changes);
    }

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static bool Same(LegalEntity entity, Resolved? responsible, string? signerJson) =>
        entity.SignerJson == signerJson && entity.ResolvedPersonId == responsible?.PersonId && entity.ResolvedPersonName == responsible?.DisplayName
        && entity.ResolvedUnitId == responsible?.UnitId && entity.ResolvedIsOverride == (responsible?.IsOverride ?? false);

    private void CopyFrom(LegalEntity o)
    {
        LegalNameAr = o.LegalNameAr; LegalNameEn = o.LegalNameEn; DisplayNameAr = o.DisplayNameAr; DisplayNameEn = o.DisplayNameEn;
        RegistrationNumber = o.RegistrationNumber; TaxId = o.TaxId; CountryCode = o.CountryCode; Address = o.Address; Domains = [.. o.Domains]; PrimaryDomain = o.PrimaryDomain;
        ResponsibleUnitId = o.ResponsibleUnitId; ResponsiblePersonId = o.ResponsiblePersonId; SignerUnitId = o.SignerUnitId;
        ContactEmail = o.ContactEmail; ContactPhone = o.ContactPhone;
        PrivacyPolicyUrl = o.PrivacyPolicyUrl; TermsUrl = o.TermsUrl; DataDeletionUrl = o.DataDeletionUrl;
    }

    private static string? SignerText(LegalEntity? e) =>
        e?.SignerJson is null ? null : JsonSerializer.Deserialize<SignerDto>(e.SignerJson, Web) is { } s ? $"{s.DisplayName} ({s.UnitNameEn})" : null;

    private static string? DomainsText(LegalEntity? e) =>
        e is null || e.Domains.Count == 0 ? null : string.Join(", ", e.Domains.Select(d => d == e.PrimaryDomain ? $"{d} (primary)" : d));

    /// <summary>
    /// The domains as saved: each a valid host name in lowercase, duplicates dropped, at most <see cref="MaxDomains"/>. At most
    /// one is flagged primary (a duplicate's flag counts); when none is, the first is.
    /// </summary>
    private static (List<string> Domains, string? Primary) ParseDomains(IReadOnlyList<LegalEntityDomainDto>? requested)
    {
        var list = new List<string>();
        var flagged = new List<string>();
        foreach (var item in requested ?? [])
        {
            if (Rules.Domain(item.Domain, "A domain") is not { } domain) continue;
            if (!list.Contains(domain)) list.Add(domain);
            if (item.IsPrimary && !flagged.Contains(domain)) flagged.Add(domain);
        }
        if (list.Count > MaxDomains) throw new DomainException($"A tenant has at most {MaxDomains} domains.");
        if (flagged.Count > 1) throw new DomainException("Only one domain can be the primary one.");
        return (list, flagged.Count == 1 ? flagged[0] : list.FirstOrDefault());
    }

    /// <summary>Every field whose value differs between <paramref name="before"/> (null: a record that was never saved) and <paramref name="after"/>.</summary>
    private static List<LegalEntityFieldChange> Diff(LegalEntity? before, LegalEntity after)
    {
        var changes = new List<LegalEntityFieldChange>();
        void Field(string name, string? old, string? now)
        {
            if (!string.Equals(old, now, StringComparison.Ordinal)) changes.Add(new LegalEntityFieldChange(name, old, now));
        }
        Field(LegalEntityFields.LegalNameAr, before?.LegalNameAr, after.LegalNameAr);
        Field(LegalEntityFields.LegalNameEn, before?.LegalNameEn, after.LegalNameEn);
        Field(LegalEntityFields.DisplayNameAr, before?.DisplayNameAr, after.DisplayNameAr);
        Field(LegalEntityFields.DisplayNameEn, before?.DisplayNameEn, after.DisplayNameEn);
        Field(LegalEntityFields.RegistrationNumber, before?.RegistrationNumber, after.RegistrationNumber);
        Field(LegalEntityFields.TaxId, before?.TaxId, after.TaxId);
        Field(LegalEntityFields.CountryCode, before?.CountryCode, after.CountryCode);
        Field(LegalEntityFields.Address, before?.Address, after.Address);
        Field(LegalEntityFields.Domains, DomainsText(before), DomainsText(after));
        Field(LegalEntityFields.ResponsibleUnitId, before?.ResponsibleUnitId?.ToString(), after.ResponsibleUnitId?.ToString());
        Field(LegalEntityFields.ResponsiblePersonId, before?.ResponsiblePersonId?.ToString(), after.ResponsiblePersonId?.ToString());
        Field(LegalEntityFields.SignerUnitId, before?.SignerUnitId?.ToString(), after.SignerUnitId?.ToString());
        Field(LegalEntityFields.Signer, SignerText(before), SignerText(after));
        Field(LegalEntityFields.ContactEmail, before?.ContactEmail, after.ContactEmail);
        Field(LegalEntityFields.ContactPhone, before?.ContactPhone, after.ContactPhone);
        Field(LegalEntityFields.PrivacyPolicyUrl, before?.PrivacyPolicyUrl, after.PrivacyPolicyUrl);
        Field(LegalEntityFields.TermsUrl, before?.TermsUrl, after.TermsUrl);
        Field(LegalEntityFields.DataDeletionUrl, before?.DataDeletionUrl, after.DataDeletionUrl);
        return changes;
    }
}

/// <summary>
/// One save of a legal entity (append-only): who (token issuer and subject, and the name the org knows them by, when it
/// does), when, the version it made and the changed fields with their old and new values as JSON.
/// </summary>
public sealed class LegalEntityAuditEntry : AggregateRoot<Guid>
{
    private LegalEntityAuditEntry() { } // EF Core

    public Guid OrgId { get; private set; }
    public string SeedId { get; private set; } = "";
    public DateTimeOffset At { get; private set; }
    public string ByIssuer { get; private set; } = "";
    public string BySubject { get; private set; } = "";
    public string? ByName { get; private set; }
    public int Version { get; private set; }

    /// <summary>The <see cref="LegalEntityFieldChange"/>s as JSON (web defaults).</summary>
    public string Changes { get; private set; } = "[]";

    public static LegalEntityAuditEntry Create(LegalEntity entity, string? byName, string changesJson) => new()
    {
        Id = Guid.CreateVersion7(),
        OrgId = entity.OrgId,
        SeedId = entity.Id,
        At = entity.UpdatedAt,
        ByIssuer = entity.UpdatedByIssuer,
        BySubject = entity.UpdatedBySubject,
        ByName = Rules.Optional(byName, "A name", Rules.NameMaxLength),
        Version = entity.Version,
        Changes = changesJson
    };
}
