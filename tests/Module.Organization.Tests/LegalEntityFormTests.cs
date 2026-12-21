using soft.square.net.Module.Organization.Model;
using soft.square.net.WebApi.Modules.Organization.Client;

namespace soft.square.net.Module.Organization.Tests;

/// <summary>The legal entity form: blank texts clear a field, the version travels, and the completeness line follows the contract's rule.</summary>
public class LegalEntityFormTests
{
    private static LegalEntityDto Saved() => new() { SeedId = "seed-1", OrgId = Guid.NewGuid(), Version = 3, LegalNameAr = "شركة", CountryCode = "EG" };

    [Fact]
    public void TheFormKeepsWhatWasReadAndSendsTheVersionBack()
    {
        var form = LegalEntityForm.From(Saved());

        (form.SeedId, form.Version, form.LegalNameAr, form.CountryCode).ShouldBe(("seed-1", 3, "شركة", "EG"));
        var request = form.ToRequest();
        (request.Version, request.LegalNameAr, request.CountryCode).ShouldBe((3, "شركة", "EG"));
    }

    [Fact]
    public void BlankTextsAreSentAsNothingAndOthersTrimmed()
    {
        var form = LegalEntityForm.From(Saved());
        form.TaxId = "   ";
        form.Address = "  Cairo ";
        form.ResponsiblePersonId = Guid.NewGuid();

        var request = form.ToRequest();

        (request.TaxId, request.Address, request.ResponsiblePersonId).ShouldBe((null, "Cairo", form.ResponsiblePersonId));
    }

    [Fact]
    public void ANewFormMissesEveryRequiredFieldAndAFilledOneNone()
    {
        new LegalEntityForm().Missing(hasResponsible: false).ShouldBe(
            ["LegalName", "DisplayName", "RegistrationNumber", "CountryCode", "Address", "WebsiteDomain", "ResponsiblePerson", "ContactEmail"]);

        var form = new LegalEntityForm
        {
            LegalNameEn = "Co", DisplayNameAr = "ع", RegistrationNumber = "1", CountryCode = "EG", Address = "A", WebsiteDomain = "a.com", ContactEmail = "a@a.com",
        };
        form.Missing(hasResponsible: true).ShouldBeEmpty();
        form.Missing(hasResponsible: false).ShouldBe(["ResponsiblePerson"]);
        form.ResponsiblePersonId = Guid.NewGuid();
        form.Missing(hasResponsible: false).ShouldBeEmpty();
        form.Missing(hasResponsible: true, requirePageUrls: true).ShouldBe(["PrivacyPolicyUrl", "TermsUrl", "DataDeletionUrl"]);
    }

    [Fact]
    public void EveryFieldNameHasAnEnglishText()
    {
        LegalEntityView.Fields.Select(LegalEntityView.FieldText).Distinct().Count().ShouldBe(LegalEntityView.Fields.Count);
        LegalEntityView.FieldText("Unknown").ShouldBe("Unknown");
    }
}
