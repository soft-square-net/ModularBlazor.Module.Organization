using soft.square.net.WebApi.Modules.Organization.Client;

namespace soft.square.net.Module.Organization.Model;

/// <summary>The legal entity form: what the page edits, to and from the API's records.</summary>
public sealed class LegalEntityForm
{
    public string SeedId { get; set; } = "";
    public int Version { get; set; }
    public string? LegalNameAr { get; set; }
    public string? LegalNameEn { get; set; }
    public string? DisplayNameAr { get; set; }
    public string? DisplayNameEn { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? TaxId { get; set; }
    public string? CountryCode { get; set; }
    public string? Address { get; set; }

    /// <summary>The tenant's domains; at most one is primary (the first when none is flagged).</summary>
    public List<DomainRow> Domains { get; set; } = [];

    /// <summary>The unit whose head is responsible; null: the org's root unit (the Organization head).</summary>
    public Guid? ResponsibleUnitId { get; set; }

    /// <summary>A person chosen instead of the unit's head; null: the head.</summary>
    public Guid? ResponsiblePersonId { get; set; }

    /// <summary>The unit whose head signs the platform apps' developer terms; null: the org's Development unit.</summary>
    public Guid? SignerUnitId { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? PrivacyPolicyUrl { get; set; }
    public string? TermsUrl { get; set; }
    public string? DataDeletionUrl { get; set; }

    /// <summary>Makes <paramref name="row"/> the only primary domain.</summary>
    public void MakePrimary(DomainRow row) { foreach (var d in Domains) d.IsPrimary = d == row; }

    /// <summary>Adds an empty row; the first one is primary.</summary>
    public void AddDomain() => Domains.Add(new DomainRow { IsPrimary = Domains.Count == 0 });

    /// <summary>Removes a row; when it was the primary one, the first remaining row becomes primary.</summary>
    public void RemoveDomain(DomainRow row)
    {
        Domains.Remove(row);
        if (Domains.Count > 0 && !Domains.Any(d => d.IsPrimary)) Domains[0].IsPrimary = true;
    }

    public static LegalEntityForm From(LegalEntityDto e) => new()
    {
        SeedId = e.SeedId, Version = e.Version, LegalNameAr = e.LegalNameAr, LegalNameEn = e.LegalNameEn, DisplayNameAr = e.DisplayNameAr,
        DisplayNameEn = e.DisplayNameEn, RegistrationNumber = e.RegistrationNumber, TaxId = e.TaxId, CountryCode = e.CountryCode, Address = e.Address,
        Domains = [.. (e.Domains ?? []).Select(d => new DomainRow { Domain = d.Domain, IsPrimary = d.IsPrimary })], ResponsibleUnitId = e.ResponsibleUnitId, ResponsiblePersonId = e.ResponsiblePersonId, SignerUnitId = e.SignerUnitId, ContactEmail = e.ContactEmail,
        ContactPhone = e.ContactPhone, PrivacyPolicyUrl = e.PrivacyPolicyUrl, TermsUrl = e.TermsUrl, DataDeletionUrl = e.DataDeletionUrl,
    };

    public UpdateLegalEntityRequest ToRequest() => new()
    {
        Version = Version, LegalNameAr = Blank(LegalNameAr), LegalNameEn = Blank(LegalNameEn), DisplayNameAr = Blank(DisplayNameAr),
        DisplayNameEn = Blank(DisplayNameEn), RegistrationNumber = Blank(RegistrationNumber), TaxId = Blank(TaxId), CountryCode = Blank(CountryCode),
        Address = Blank(Address), Domains = [.. Domains.Where(d => !Empty(d.Domain)).Select(d => new LegalEntityDomainDto { Domain = d.Domain!.Trim(), IsPrimary = d.IsPrimary })], ResponsibleUnitId = ResponsibleUnitId, ResponsiblePersonId = ResponsiblePersonId, SignerUnitId = SignerUnitId,
        ContactEmail = Blank(ContactEmail), ContactPhone = Blank(ContactPhone), PrivacyPolicyUrl = Blank(PrivacyPolicyUrl), TermsUrl = Blank(TermsUrl),
        DataDeletionUrl = Blank(DataDeletionUrl),
    };

    /// <summary>
    /// The required fields still empty in the form (the names of <c>LegalEntityFields</c> in Organization.Contracts: the same
    /// rule as <c>LegalEntityCompleteness.Missing</c>). <paramref name="hasResponsible"/>: the saved record names a responsible
    /// person (the form cannot know the unit's head).
    /// </summary>
    public IReadOnlyList<string> Missing(bool hasResponsible, bool requirePageUrls = false)
    {
        var missing = new List<string>();
        if (Empty(LegalNameAr) && Empty(LegalNameEn)) missing.Add("LegalName");
        if (Empty(DisplayNameAr) && Empty(DisplayNameEn)) missing.Add("DisplayName");
        if (Empty(RegistrationNumber)) missing.Add("RegistrationNumber");
        if (Empty(CountryCode)) missing.Add("CountryCode");
        if (Empty(Address)) missing.Add("Address");
        if (!Domains.Any(d => !Empty(d.Domain))) missing.Add("Domains");
        if (!hasResponsible && ResponsiblePersonId is null) missing.Add("ResponsiblePerson");
        if (Empty(ContactEmail)) missing.Add("ContactEmail");
        if (requirePageUrls)
        {
            if (Empty(PrivacyPolicyUrl)) missing.Add("PrivacyPolicyUrl");
            if (Empty(TermsUrl)) missing.Add("TermsUrl");
            if (Empty(DataDeletionUrl)) missing.Add("DataDeletionUrl");
        }
        return missing;
    }

    private static bool Empty(string? text) => string.IsNullOrWhiteSpace(text);

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>The texts of the legal entity page that come from data (field names), so they can be translated.</summary>
public static class LegalEntityView
{
    /// <summary>Every field name the completeness check or the audit trail can report.</summary>
    public static IReadOnlyList<string> Fields { get; } =
    [
        "LegalName", "DisplayName", "ResponsiblePerson",
        "LegalNameAr", "LegalNameEn", "DisplayNameAr", "DisplayNameEn",
        "RegistrationNumber", "TaxId", "CountryCode", "Address",
        "Domains", "ResponsibleUnitId", "ResponsiblePersonId", "SignerUnitId", "Signer", "ContactEmail",
        "ContactPhone", "PrivacyPolicyUrl", "TermsUrl", "DataDeletionUrl",
    ];

    /// <summary>The English text of a field name (the page translates it).</summary>
    public static string FieldText(string field) => field switch
    {
        "LegalName" => "Legal name",
        "DisplayName" => "Display name",
        "ResponsiblePerson" => "Responsible person",
        "LegalNameAr" => "Legal name (Arabic)",
        "LegalNameEn" => "Legal name (English)",
        "DisplayNameAr" => "Display name (Arabic)",
        "DisplayNameEn" => "Display name (English)",
        "RegistrationNumber" => "Registration or licence number",
        "TaxId" => "Tax id",
        "CountryCode" => "Country",
        "Address" => "Address",
        "Domains" => "Domains",
        "ResponsibleUnitId" => "Responsible unit",
        "ResponsiblePersonId" => "Responsible person (chosen)",
        "SignerUnitId" => "Signer unit",
        "Signer" => "Signer",
        "ContactEmail" => "Contact email",
        "ContactPhone" => "Contact phone",
        "PrivacyPolicyUrl" => "Privacy policy URL",
        "TermsUrl" => "Terms URL",
        "DataDeletionUrl" => "Data-deletion URL",
        _ => field,
    };
}

/// <summary>One domain line of the form.</summary>
public sealed class DomainRow
{
    public string? Domain { get; set; }
    public bool IsPrimary { get; set; }
}
