using System.Net;
using System.Text;
using System.Text.Json;
using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.UseCases;

namespace soft.square.net.WebApi.Modules.Organization.UnitTests.Contracts;

/// <summary>The legal entity contract other modules read: completeness, the JSON it travels as, the HTTP reader, the event and the permissions.</summary>
public class LegalEntityContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static LegalEntityDto Complete() => LegalEntityDto.Empty("seed-1", Guid.NewGuid()) with
    {
        LegalNameAr = "شركة", DisplayNameEn = "Daily", RegistrationNumber = "CR-1", CountryCode = "EG", Address = "Cairo", Domains = [new LegalEntityDomainDto("news.example.com", true)],
        ContactEmail = "legal@example.com", ResponsiblePerson = new ResponsiblePersonDto(Guid.NewGuid(), "Hana", null, false), Version = 1,
    };

    /// <summary>Records compare their domain list by reference: compare the list by its items.</summary>
    private static void Same(LegalEntityDto actual, LegalEntityDto expected)
    {
        actual.Domains.ShouldBe(expected.Domains);
        actual.PrimaryDomain.ShouldBe(expected.PrimaryDomain);
        (actual with { Domains = expected.Domains }).ShouldBe(expected);
    }

    [Fact]
    public void TheSignerIsOptionalForTheNormalCheckAndMissingForPlatformApps()
    {
        var entity = Complete();
        LegalEntityCompleteness.Missing(entity).ShouldBeEmpty();
        LegalEntityCompleteness.MissingForPlatformApps(entity).ShouldBe([LegalEntityFields.Signer]);
        LegalEntityCompleteness.MissingForPlatformApps(entity, requirePageUrls: true).ShouldBe(
            [LegalEntityFields.PrivacyPolicyUrl, LegalEntityFields.TermsUrl, LegalEntityFields.DataDeletionUrl, LegalEntityFields.Signer]);

        var unit = Guid.NewGuid();
        var signed = entity with { SignerUnitId = unit, Signer = new SignerDto(Guid.NewGuid(), "Sami", "unit-admin", "Unit admin", "مسؤول", unit, "Development", "التطوير", SignerUnitRules.Name) };
        LegalEntityCompleteness.MissingForPlatformApps(signed).ShouldBeEmpty();
        LegalEntityCompleteness.MissingForPlatformApps(null).ShouldContain(LegalEntityFields.Signer);
        JsonSerializer.Deserialize<LegalEntityDto>(JsonSerializer.Serialize(signed, Web), Web)!.Signer.ShouldBe(signed.Signer);
    }

    [Fact]
    public void NothingFilledInMissesEveryRequiredField()
    {
        var expected = new[]
        {
            LegalEntityFields.LegalName, LegalEntityFields.DisplayName, LegalEntityFields.RegistrationNumber, LegalEntityFields.CountryCode,
            LegalEntityFields.Address, LegalEntityFields.Domains, LegalEntityFields.ResponsiblePerson, LegalEntityFields.ContactEmail,
        };

        LegalEntityCompleteness.Missing(null).ShouldBe(expected);
        LegalEntityCompleteness.Missing(LegalEntityDto.Empty("s", Guid.NewGuid())).ShouldBe(expected);
        LegalEntityCompleteness.IsComplete(null).ShouldBeFalse();
    }

    [Fact]
    public void ACompleteRecordNeedsNeitherTaxIdNorPhoneNorPageUrlsUntilAskedFor()
    {
        var entity = Complete();

        LegalEntityCompleteness.Missing(entity).ShouldBeEmpty();
        LegalEntityCompleteness.IsComplete(entity).ShouldBeTrue();
        LegalEntityCompleteness.Missing(entity, requirePageUrls: true)
            .ShouldBe([LegalEntityFields.PrivacyPolicyUrl, LegalEntityFields.TermsUrl, LegalEntityFields.DataDeletionUrl]);
        LegalEntityCompleteness.Missing(entity with { PrivacyPolicyUrl = "https://a/p", TermsUrl = "https://a/t", DataDeletionUrl = "https://a/d" }, true).ShouldBeEmpty();
    }

    [Fact]
    public void OneLanguageOfTheNamesIsEnoughAndBlankIsMissing()
    {
        var entity = Complete();

        LegalEntityCompleteness.Missing(entity with { LegalNameAr = null, LegalNameEn = "Co" }).ShouldBeEmpty();
        LegalEntityCompleteness.Missing(entity with { LegalNameAr = "  ", DisplayNameEn = " " })
            .ShouldBe([LegalEntityFields.LegalName, LegalEntityFields.DisplayName]);
        LegalEntityCompleteness.Missing(entity with { ResponsiblePerson = null, Address = null }).ShouldBe([LegalEntityFields.Address, LegalEntityFields.ResponsiblePerson]);
    }

    [Fact]
    public void TheRecordSurvivesItsJsonAndAnOlderPayloadReadsWithNulls()
    {
        var entity = Complete();
        var back = JsonSerializer.Deserialize<LegalEntityDto>(JsonSerializer.Serialize(entity, Web), Web)!;
        Same(back, entity);

        var minimal = JsonSerializer.Deserialize<LegalEntityDto>($$"""{"seedId":"s","orgId":"{{Guid.NewGuid()}}","version":0}""", Web)!;
        (minimal.Version, minimal.LegalNameAr, minimal.ResponsiblePerson).ShouldBe((0, null, null));
    }

    [Fact]
    public void TheEventHasAValidTypeAndCarriesTheWholeRecord()
    {
        OrgEvents.All.ShouldContain(OrgEvents.LegalEntityChanged);
        OrgEvents.LegalEntityChanged.ShouldBe("org.legal-entity-changed.v1");
        OrgEvents.LegalEntitySubject("seed-1").ShouldBe("legal-entity:seed-1");
        var entity = Complete();

        var back = JsonSerializer.Deserialize<LegalEntityChanged>(JsonSerializer.Serialize(new LegalEntityChanged(entity), Web), Web)!;

        Same(back.Entity, entity);
    }

    [Fact]
    public void ThePermissionsAreInTheManifestAndTheLocalRouteIsUnderLocal()
    {
        var names = OrganizationPermissions.All.Select(p => p.Name).ToList();
        names.ShouldContain("org.legal-entity.manage");
        names.ShouldContain("org.legal-entity.read");
        LocalRoutes.LegalEntity.ShouldBe("local/legal-entity");
    }

    [Fact]
    public async Task TheHttpReaderAsksTheLocalRouteAndAnswersNullFor404()
    {
        var entity = Complete();
        var found = new HttpLegalEntityReader(new HttpClient(new Stub(_ => Json(entity))) { BaseAddress = new Uri("https://gateway/api/organization/") });
        Same((await found.GetAsync(TestContext.Current.CancellationToken))!, entity);

        string? asked = null;
        var none = new HttpLegalEntityReader(new HttpClient(new Stub(r => { asked = r.RequestUri!.AbsolutePath; return new HttpResponseMessage(HttpStatusCode.NotFound); }))
            { BaseAddress = new Uri("https://gateway/api/organization/") });
        (await none.GetAsync(TestContext.Current.CancellationToken)).ShouldBeNull();
        asked.ShouldBe("/api/organization/local/legal-entity");

        var failing = new HttpLegalEntityReader(new HttpClient(new Stub(_ => new HttpResponseMessage(HttpStatusCode.Forbidden))) { BaseAddress = new Uri("https://gateway/api/organization/") });
        await Should.ThrowAsync<HttpRequestException>(() => failing.GetAsync(TestContext.Current.CancellationToken));
    }

    private static HttpResponseMessage Json(object value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value, Web), Encoding.UTF8, "application/json") };

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request));
    }
}
