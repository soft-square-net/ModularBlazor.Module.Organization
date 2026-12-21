using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.Core;
using soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PositionAggregate;

namespace soft.square.net.WebApi.Modules.Organization.UnitTests.Core;

/// <summary>The legal entity's field rules, its save (version, changes) and who heads a unit.</summary>
public class LegalEntityRules
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("EG", "EG")]
    [InlineData(" sa ", "SA")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ACountryIsATwoLetterCodeInUpperCase(string? input, string? expected) => Rules.CountryCode(input).ShouldBe(expected);

    [Theory]
    [InlineData("EGY")]
    [InlineData("E")]
    [InlineData("1A")]
    [InlineData("مصر")]
    public void AnythingElseIsNotACountry(string input) => Should.Throw<DomainException>(() => Rules.CountryCode(input));

    [Theory]
    [InlineData("Legal@Example.com", "legal@example.com")]
    [InlineData("press@news.example.co.uk", "press@news.example.co.uk")]
    [InlineData("  ", null)]
    public void AnEmailIsOneLowercaseMailbox(string input, string? expected) => Rules.Email(input, "Email").ShouldBe(expected);

    [Theory]
    [InlineData("nobody")]
    [InlineData("a@b")]
    [InlineData("a@b.com, c@d.com")]
    [InlineData("Name <a@b.com>")]
    [InlineData("a b@c.com")]
    public void ABrokenEmailIsRefused(string input) => Should.Throw<DomainException>(() => Rules.Email(input, "Email"));

    [Fact]
    public void AnEmailIsAtMost254Characters() =>
        Should.Throw<DomainException>(() => Rules.Email(new string('a', 250) + "@b.com", "Email"));

    [Theory]
    [InlineData("News.Example.com", "news.example.com")]
    [InlineData("example.com", "example.com")]
    [InlineData("موقع.مصر", "موقع.مصر")]
    [InlineData("xn--mgbh0fb.xn--wgbh1c", "xn--mgbh0fb.xn--wgbh1c")]
    public void ADomainIsALowercaseHostName(string input, string expected) => Rules.Domain(input, "Domain").ShouldBe(expected);

    [Theory]
    [InlineData("https://news.example.com")]
    [InlineData("news.example.com/path")]
    [InlineData("news.example.com:8080")]
    [InlineData("localhost")]
    [InlineData("-bad.example.com")]
    [InlineData("a..b.com")]
    [InlineData("has space.com")]
    public void AnythingButAHostNameIsRefused(string input) => Should.Throw<DomainException>(() => Rules.Domain(input, "Domain"));

    [Fact]
    public void ADomainLabelIsAtMost63Characters() =>
        Should.Throw<DomainException>(() => Rules.Domain(new string('a', 64) + ".com", "Domain"));

    [Theory]
    [InlineData("https://news.example.com/privacy")]
    [InlineData("https://news.example.com")]
    public void AnHttpsAddressIsKept(string input) => Rules.HttpsUrl(input, "URL").ShouldBe(input);

    [Theory]
    [InlineData("http://news.example.com/privacy")]
    [InlineData("/privacy")]
    [InlineData("news.example.com/privacy")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://news example.com")]
    public void AnythingButAnAbsoluteHttpsAddressIsRefused(string input) => Should.Throw<DomainException>(() => Rules.HttpsUrl(input, "URL"));

    [Theory]
    [InlineData("+20 2 1234 5678")]
    [InlineData("(02) 1234-5678")]
    [InlineData("01012345678")]
    public void APhoneIsDigitsWithSeparators(string input) => Rules.Phone(input, "Phone").ShouldBe(input);

    [Theory]
    [InlineData("call me")]
    [InlineData("123")]
    [InlineData("+1234567890123456")]
    [InlineData("12-34-ab-56")]
    public void ABrokenPhoneIsRefused(string input) => Should.Throw<DomainException>(() => Rules.Phone(input, "Phone"));

    private static UpdateLegalEntityRequest Request(int version = 0, string? legalEn = "Daily News Co.", string? country = "eg", IReadOnlyList<LegalEntityDomainDto>? domains = null) =>
        new(null, legalEn, null, "Daily", "CR-1", null, country, null, domains ?? [new("News.example.com", false)], null, null, "legal@example.com", null, null, null, null, version);

    [Fact]
    public void TheFirstSaveCreatesVersionOneAndListsEveryFilledFieldAsChanged()
    {
        var (entity, changes) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), null, null, "https://id.test", "admin", Now);

        (entity.Id, entity.Version, entity.CreatedAt, entity.UpdatedAt, entity.UpdatedBySubject).ShouldBe(("seed-1", 1, Now, Now, "admin"));
        (entity.CountryCode, entity.PrimaryDomain).ShouldBe(("EG", "news.example.com"));
        entity.Domains.ShouldBe(["news.example.com"]);
        changes.Select(c => c.Field).ShouldBe([
            LegalEntityFields.LegalNameEn, LegalEntityFields.DisplayNameEn, LegalEntityFields.RegistrationNumber, LegalEntityFields.CountryCode,
            LegalEntityFields.Domains, LegalEntityFields.ContactEmail]);
    }

    private static LegalEntity Save(params LegalEntityDomainDto[] domains) =>
        LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(domains: domains), null, null, "https://id.test", "admin", Now).Entity;

    [Fact]
    public void TheFirstDomainIsPrimaryWhenNoneIsFlaggedAndAFlaggedOneWins()
    {
        Save(new LegalEntityDomainDto("a.com", false), new LegalEntityDomainDto("b.com", false)).PrimaryDomain.ShouldBe("a.com");
        var entity = Save(new LegalEntityDomainDto("a.com", false), new LegalEntityDomainDto("B.com", true), new LegalEntityDomainDto("a.com", false), new LegalEntityDomainDto(" ", false));
        entity.Domains.ShouldBe(["a.com", "b.com"]);
        entity.PrimaryDomain.ShouldBe("b.com");
        Save().PrimaryDomain.ShouldBeNull();
    }

    [Fact]
    public void TwoPrimaryDomainsOrTooManyOrABrokenOneAreRefused()
    {
        Should.Throw<DomainException>(() => Save(new LegalEntityDomainDto("a.com", true), new LegalEntityDomainDto("b.com", true)));
        Should.Throw<DomainException>(() => Save(Enumerable.Range(0, 21).Select(i => new LegalEntityDomainDto($"d{i}.com", false)).ToArray()));
        Should.Throw<DomainException>(() => Save(new LegalEntityDomainDto("https://a.com", true)));
    }

    [Fact]
    public void ALaterSaveListsOnlyWhatChangedWithItsOldAndNewValues()
    {
        var (entity, _) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), null, null, "i", "admin", Now);

        var (again, changes) = LegalEntity.Apply(entity, entity.OrgId, "seed-1", Request(1, legalEn: "Daily News Company"), null, null, "i", "other", Now.AddHours(1));

        again.ShouldBeSameAs(entity);
        (again.Version, again.UpdatedBySubject, again.UpdatedAt).ShouldBe((2, "other", Now.AddHours(1)));
        changes.ShouldBe([new LegalEntityFieldChange(LegalEntityFields.LegalNameEn, "Daily News Co.", "Daily News Company")]);
    }

    [Fact]
    public void ASaveThatChangesNothingKeepsTheVersion()
    {
        var (entity, _) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), null, null, "i", "admin", Now);

        var (same, changes) = LegalEntity.Apply(entity, entity.OrgId, "seed-1", Request(1), null, null, "i", "other", Now.AddHours(1));

        changes.ShouldBeEmpty();
        (same.Version, same.UpdatedBySubject).ShouldBe((1, "admin"));
    }

    [Fact]
    public void TheVersionMustBeTheOneRead()
    {
        var (entity, _) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), null, null, "i", "admin", Now);

        Should.Throw<DomainException>(() => LegalEntity.Apply(entity, entity.OrgId, "seed-1", Request(0), null, null, "i", "admin", Now));
        Should.Throw<DomainException>(() => LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(3), null, null, "i", "admin", Now));
    }

    [Fact]
    public void ABrokenFieldRefusesTheWholeSaveAndLeavesTheRecordAlone()
    {
        var (entity, _) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), null, null, "i", "admin", Now);

        Should.Throw<DomainException>(() => LegalEntity.Apply(entity, entity.OrgId, "seed-1", Request(1, legalEn: "Changed", country: "EGY"), null, null, "i", "admin", Now));

        (entity.Version, entity.LegalNameEn, entity.CountryCode).ShouldBe((1, "Daily News Co.", "EG"));
    }

    [Fact]
    public void AChangedResponsiblePersonAloneIsAnewVersionWithNoFieldChanges()
    {
        var (entity, _) = LegalEntity.Apply(null, Guid.NewGuid(), "seed-1", Request(), new LegalEntity.Resolved(Guid.NewGuid(), "Old Head", null, false), null, "i", "admin", Now);
        var newHead = new LegalEntity.Resolved(Guid.NewGuid(), "New Head", null, false);

        var (again, changes) = LegalEntity.Apply(entity, entity.OrgId, "seed-1", Request(1), newHead, null, "i", "admin", Now.AddDays(1));

        changes.ShouldBeEmpty();
        (again.Version, again.ResolvedPersonName, again.ResolvedPersonId).ShouldBe((2, "New Head", newHead.PersonId));
    }

    // --- Who heads a unit ---

    private static UnitHeads.Candidate Member(Guid person, string? position, int fromDay = 1, int? toDay = null, bool primary = false) =>
        new(person, position, Now.AddDays(fromDay - 10), toDay is null ? null : Now.AddDays(toDay.Value - 10), primary);

    [Fact]
    public void AHeadIsTheMostSeniorCurrentPosition()
    {
        Guid head = Guid.NewGuid(), manager = Guid.NewGuid(), admin = Guid.NewGuid(), moderator = Guid.NewGuid();

        UnitHeads.Pick([Member(admin, PositionDefinition.UnitAdminKey), Member(manager, PositionDefinition.ManagerKey), Member(moderator, "moderator")], Now).ShouldBe(manager);
        UnitHeads.Pick([Member(manager, PositionDefinition.ManagerKey), Member(head, "head")], Now).ShouldBe(head);
        UnitHeads.Pick([Member(moderator, "moderator"), Member(Guid.NewGuid(), null)], Now).ShouldBeNull();
        UnitHeads.Pick([], Now).ShouldBeNull();
    }

    [Fact]
    public void EndedOrFutureMembershipsDoNotCountAndTiesGoToThePrimaryThenTheLongestHolder()
    {
        Guid ended = Guid.NewGuid(), future = Guid.NewGuid(), first = Guid.NewGuid(), second = Guid.NewGuid(), primary = Guid.NewGuid();
        var manager = PositionDefinition.ManagerKey;

        UnitHeads.Pick([Member(ended, manager, 1, 5), Member(future, manager, 20)], Now).ShouldBeNull();
        UnitHeads.Pick([Member(second, manager, 5), Member(first, manager, 2)], Now).ShouldBe(first);
        UnitHeads.Pick([Member(first, manager, 2), Member(primary, manager, 8, primary: true)], Now).ShouldBe(primary);
    }
}
