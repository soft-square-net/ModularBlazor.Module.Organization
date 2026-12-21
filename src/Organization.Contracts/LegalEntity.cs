using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace soft.square.net.Organization.Contracts;

// The legal entity of a tenant: who runs the news site in law. One record per tenant (a tenant seed), kept by the central
// service, written by the tenant's admins, and replicated to the tenant's replica like every other org fact. Other
// modules (Social: the privacy, terms and data-deletion pages and the Connect buttons) read it through ILegalEntityReader.

/// <summary>
/// The person a legal entity names as responsible: the head of the chosen unit (the org's root unit, "the Organization
/// head", or a press-owner unit), or the person picked to override that. Only what a public page needs: no email address.
/// <see cref="IsOverride"/>: picked by hand, not the unit's head. The name is the one the record had when it was last saved.
/// </summary>
public sealed record ResponsiblePersonDto(Guid PersonId, string DisplayName, Guid? UnitId, bool IsOverride);

/// <summary>How the signer's unit was found (<see cref="SignerDto.UnitRule"/>).</summary>
public static class SignerUnitRules
{
    /// <summary>The record names the unit (<c>SignerUnitId</c>).</summary>
    public const string Chosen = "chosen";

    /// <summary>None chosen: the first unit (shallowest, then by path) tagged, categorised or typed <c>development</c>.</summary>
    public const string Category = "category";

    /// <summary>None chosen and none marked: the first unit whose name is Development (<c>Development</c> or <c>التطوير</c>).</summary>
    public const string Name = "name";
}

/// <summary>
/// The person who signs for the organization when a platform's developer terms (Meta, Google) are accepted: the head of the
/// signer unit (the chosen one, else the org's Development unit). Only what a signature page needs: no email address.
/// The position title is the head's position in that unit (its English and Arabic names). Values are as of the last save.
/// </summary>
/// <param name="UnitRule">How the unit was found: one of <see cref="SignerUnitRules"/>.</param>
public sealed record SignerDto(
    Guid PersonId, string DisplayName, string? PositionKey, string? PositionTitleEn, string? PositionTitleAr,
    Guid UnitId, string UnitNameEn, string UnitNameAr, string UnitRule);

/// <summary>One domain of the tenant. Exactly one of a non-empty list is primary (the first, unless another is flagged).</summary>
public sealed record LegalEntityDomainDto(string Domain, bool IsPrimary);

/// <summary>
/// A tenant's legal entity. Every text is optional: a tenant that never filled it in has <see cref="Version"/> 0 and
/// nothing else (<see cref="LegalEntityCompleteness"/> says what is missing for a purpose).
/// </summary>
/// <param name="SeedId">The tenant's seed id: the record's key (one per tenant).</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2, uppercase (<c>EG</c>, <c>SA</c>).</param>
/// <param name="Domains">The tenant's domains, lowercase, no scheme or path (<c>news.example.com</c>); exactly one is primary when there are any. <see cref="PrimaryDomain"/> is that one: Social hosts the platform-level pages on it.</param>
/// <param name="ResponsibleUnitId">The unit whose head is responsible; null is the org's root unit (the Organization head).</param>
/// <param name="ResponsiblePersonId">A person chosen instead of the unit's head; null follows the head.</param>
/// <param name="SignerUnitId">The unit whose head signs the platform apps' developer terms; null: the org's Development unit (<see cref="SignerDto.UnitRule"/>).</param>
/// <param name="Signer">The head of that unit; null when no unit is found or it has no head. Not required by <see cref="LegalEntityCompleteness.Missing"/>.</param>
/// <param name="ContactEmail">A shared role mailbox (<c>legal@</c>, <c>press@</c>), not a person's.</param>
/// <param name="PrivacyPolicyUrl">https URL of the tenant's privacy policy page; Social may fill it in once it publishes the page.</param>
/// <param name="Version">0 until first saved; every change adds one. Writes send the version they read.</param>
/// <param name="UpdatedBy">The subject (token <c>sub</c>) of whoever saved it last.</param>
public sealed record LegalEntityDto(
    string SeedId, Guid OrgId,
    string? LegalNameAr, string? LegalNameEn, string? DisplayNameAr, string? DisplayNameEn,
    string? RegistrationNumber, string? TaxId, string? CountryCode, string? Address, IReadOnlyList<LegalEntityDomainDto> Domains,
    Guid? ResponsibleUnitId, Guid? ResponsiblePersonId, ResponsiblePersonDto? ResponsiblePerson,
    string? ContactEmail, string? ContactPhone,
    string? PrivacyPolicyUrl, string? TermsUrl, string? DataDeletionUrl,
    int Version, DateTimeOffset? UpdatedAt, string? UpdatedBy, Guid? SignerUnitId = null, SignerDto? Signer = null)
{
    /// <summary>The primary domain, or null while there are no domains.</summary>
    public string? PrimaryDomain => Domains?.FirstOrDefault(d => d.IsPrimary)?.Domain;

    /// <summary>The record of a tenant that has none yet.</summary>
    public static LegalEntityDto Empty(string seedId, Guid orgId) =>
        new(seedId, orgId, null, null, null, null, null, null, null, null, [], null, null, null, null, null, null, null, null, 0, null, null);
}

/// <summary>The legal entity as an admin edits it (<c>Domains</c>: at most one flagged primary; none flagged makes the first primary); <see cref="Version"/> is the one read (409 when it changed since). Blank texts clear a field.</summary>
public sealed record UpdateLegalEntityRequest(
    string? LegalNameAr, string? LegalNameEn, string? DisplayNameAr, string? DisplayNameEn,
    string? RegistrationNumber, string? TaxId, string? CountryCode, string? Address, IReadOnlyList<LegalEntityDomainDto>? Domains,
    Guid? ResponsibleUnitId, Guid? ResponsiblePersonId,
    string? ContactEmail, string? ContactPhone,
    string? PrivacyPolicyUrl, string? TermsUrl, string? DataDeletionUrl,
    int Version, Guid? SignerUnitId = null);

/// <summary>One field a change touched, with its values before and after (null: empty).</summary>
public sealed record LegalEntityFieldChange(string Field, string? Old, string? New);

/// <summary>One save of a legal entity: who and when, and what changed. Newest first in the list.</summary>
public sealed record LegalEntityAuditDto(
    Guid Id, string SeedId, DateTimeOffset At, string ByIssuer, string BySubject, string? ByName, int Version,
    IReadOnlyList<LegalEntityFieldChange> Changes);

/// <summary>Data of <see cref="OrgEvents.LegalEntityChanged"/>: the whole record as it is now.</summary>
public sealed record LegalEntityChanged(LegalEntityDto Entity);

/// <summary>The names of the fields <see cref="LegalEntityCompleteness"/> reports, and the audit's <see cref="LegalEntityFieldChange.Field"/> values.</summary>
public static class LegalEntityFields
{
    public const string LegalNameAr = nameof(LegalNameAr);
    public const string LegalNameEn = nameof(LegalNameEn);
    public const string DisplayNameAr = nameof(DisplayNameAr);
    public const string DisplayNameEn = nameof(DisplayNameEn);
    public const string RegistrationNumber = nameof(RegistrationNumber);
    public const string TaxId = nameof(TaxId);
    public const string CountryCode = nameof(CountryCode);
    public const string Address = nameof(Address);
    public const string Domains = nameof(Domains);
    public const string ResponsibleUnitId = nameof(ResponsibleUnitId);
    public const string ResponsiblePersonId = nameof(ResponsiblePersonId);
    public const string ContactEmail = nameof(ContactEmail);
    public const string ContactPhone = nameof(ContactPhone);
    public const string PrivacyPolicyUrl = nameof(PrivacyPolicyUrl);
    public const string TermsUrl = nameof(TermsUrl);
    public const string DataDeletionUrl = nameof(DataDeletionUrl);
    public const string SignerUnitId = nameof(SignerUnitId);

    /// <summary>The signer (a person), as the audit shows a change of it; also reported by <see cref="LegalEntityCompleteness.MissingForPlatformApps"/> when there is none.</summary>
    public const string Signer = nameof(Signer);

    /// <summary>Reported by <see cref="LegalEntityCompleteness"/> when neither the Arabic nor the English legal name is set.</summary>
    public const string LegalName = nameof(LegalName);

    /// <summary>Reported when neither the Arabic nor the English display name is set.</summary>
    public const string DisplayName = nameof(DisplayName);

    /// <summary>Reported when no responsible person can be named: the chosen unit has no head and no person was picked.</summary>
    public const string ResponsiblePerson = nameof(ResponsiblePerson);
}

/// <summary>Which required fields of a legal entity are missing.</summary>
public static class LegalEntityCompleteness
{
    /// <summary>
    /// The fields still to fill in, in form order; empty when the record is complete. Required: a legal name and a display
    /// name (in Arabic or English: one of the two), the registration or licence number, the country, the address, the
    /// a domain (one is primary), a responsible person and the contact email. Optional: the tax id and the phone.
    /// </summary>
    /// <param name="entity">The record, or null (nothing was filled in: everything required is missing).</param>
    /// <param name="requirePageUrls">Also require the privacy policy, terms and data-deletion page URLs (the generated pages
    /// exist, so a platform's review can be answered with them).</param>
    public static IReadOnlyList<string> Missing(LegalEntityDto? entity, bool requirePageUrls = false)
    {
        var missing = new List<string>();
        if (Blank(entity?.LegalNameAr) && Blank(entity?.LegalNameEn)) missing.Add(LegalEntityFields.LegalName);
        if (Blank(entity?.DisplayNameAr) && Blank(entity?.DisplayNameEn)) missing.Add(LegalEntityFields.DisplayName);
        if (Blank(entity?.RegistrationNumber)) missing.Add(LegalEntityFields.RegistrationNumber);
        if (Blank(entity?.CountryCode)) missing.Add(LegalEntityFields.CountryCode);
        if (Blank(entity?.Address)) missing.Add(LegalEntityFields.Address);
        if (entity?.Domains is not { Count: > 0 }) missing.Add(LegalEntityFields.Domains);
        if (entity?.ResponsiblePerson is null) missing.Add(LegalEntityFields.ResponsiblePerson);
        if (Blank(entity?.ContactEmail)) missing.Add(LegalEntityFields.ContactEmail);
        if (requirePageUrls)
        {
            if (Blank(entity?.PrivacyPolicyUrl)) missing.Add(LegalEntityFields.PrivacyPolicyUrl);
            if (Blank(entity?.TermsUrl)) missing.Add(LegalEntityFields.TermsUrl);
            if (Blank(entity?.DataDeletionUrl)) missing.Add(LegalEntityFields.DataDeletionUrl);
        }
        return missing;
    }

    /// <summary>
    /// <see cref="Missing"/> plus <see cref="LegalEntityFields.Signer"/> (last) when no signer is named: what a tenant that owns
    /// platform apps (Facebook, YouTube) needs. The signer stays optional for every other tenant.
    /// </summary>
    public static IReadOnlyList<string> MissingForPlatformApps(LegalEntityDto? entity, bool requirePageUrls = false)
    {
        var missing = new List<string>(Missing(entity, requirePageUrls));
        if (entity?.Signer is null) missing.Add(LegalEntityFields.Signer);
        return missing;
    }

    public static bool IsComplete(LegalEntityDto? entity, bool requirePageUrls = false) => Missing(entity, requirePageUrls).Count == 0;

    private static bool Blank(string? text) => string.IsNullOrWhiteSpace(text);
}

/// <summary>
/// The current tenant's legal entity, read from the deployment's replica (never from the central service): it keeps
/// answering while the central service is down. Null when the tenant was not created from an org's tenant seed; a tenant
/// that never filled the record in gets <see cref="LegalEntityDto.Empty"/> (<see cref="LegalEntityDto.Version"/> 0).
/// <para>Inside the Organization module it reads the replica directly. Other modules use <see cref="HttpLegalEntityReader"/>
/// over the local read API (<see cref="LocalRoutes.LegalEntity"/>): no type is shared between modules in one process.</para>
/// </summary>
public interface ILegalEntityReader
{
    Task<LegalEntityDto?> GetAsync(CancellationToken ct = default);
}

/// <summary>
/// <see cref="ILegalEntityReader"/> over the local read API, for other modules and services of the deployment. Give it an
/// <see cref="HttpClient"/> whose base address ends with the module route (<c>https://gateway/api/organization/</c>) and
/// that sends the tenant (<c>X-Tenant</c> or the host) and a signed-in caller's token.
/// </summary>
public sealed class HttpLegalEntityReader(HttpClient http) : ILegalEntityReader
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<LegalEntityDto?> GetAsync(CancellationToken ct = default)
    {
        using var response = await http.GetAsync(LocalRoutes.LegalEntity, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<LegalEntityDto>(Json, ct).ConfigureAwait(false);
    }
}
