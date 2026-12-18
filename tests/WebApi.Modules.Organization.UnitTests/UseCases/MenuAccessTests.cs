using System.Net;
using Ardalis.Specification;
using soft.square.net.WebApi.Contracts.Providers;
using soft.square.net.WebApi.Modules.Organization.Core.OrgAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PersonAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.TenantSeedAggregate;
using soft.square.net.WebApi.Modules.Organization.UnitTests.Core;
using soft.square.net.WebApi.Modules.Organization.UseCases;

namespace soft.square.net.WebApi.Modules.Organization.UnitTests.UseCases;

/// <summary>Who gets the Organization menu without holding a grant: the host asks <see cref="IModuleAccessCheck"/>.</summary>
public sealed class MenuAccessTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly ICaller _caller = Substitute.For<ICaller>();
    private readonly IOrgAccess _access = Substitute.For<IOrgAccess>();
    private readonly IReadRepository<Org> _orgs = Substitute.For<IReadRepository<Org>>();
    private readonly IReadRepository<Person> _persons = Substitute.For<IReadRepository<Person>>();
    private readonly List<Org> _allOrgs = [];
    private readonly List<Person> _allPersons = [];

    public MenuAccessTests()
    {
        _access.Caller.Returns(_caller);
        _caller.ForeignTenantId.Returns((string?)null); // a substitute's strings are "" otherwise: a foreign tenant
        _orgs.ListAsync(Arg.Any<ISpecification<Org>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ISpecification<Org>>().Evaluate(_allOrgs).ToList());
        _persons.ListAsync(Arg.Any<ISpecification<Person>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<ISpecification<Person>>().Evaluate(_allPersons).ToList());
    }

    private Org AddOrg(params (string, string)[] admins)
    {
        var org = Org.Create(Guid.NewGuid(), Guid.NewGuid(), $"org{_allOrgs.Count}", "Acme", null, admins, TreeBuilder.Now);
        _allOrgs.Add(org);
        return org;
    }

    private async Task<bool> Central(string? subject, bool platformAdmin = false)
    {
        _caller.Issuer.Returns(subject is null ? null : "https://id");
        _caller.Subject.Returns(subject);
        _caller.IsPlatformAdmin.Returns(platformAdmin);
        _access.IsSignedIn.Returns(subject is not null);
        var check = new CentralAccessCheck(_access, _orgs, _persons, Substitute.For<IReadRepository<TenantSeed>>());
        return (await check.CheckAsync(new ModuleAccessRequest(), Ct)).HasAccess;
    }

    [Fact]
    public async Task InTheCentralServiceCustomerAdminsAndPeopleOfAnOrgHaveAccess()
    {
        var org = AddOrg(("https://id", "owner"));
        _allPersons.Add(Person.Create(org.Id, "https://id", "mona", "Mona", null, null, TreeBuilder.Now));

        (await Central("owner")).ShouldBeTrue();
        (await Central("mona")).ShouldBeTrue();
        (await Central("stranger")).ShouldBeFalse();
        (await Central(null)).ShouldBeFalse();
    }

    [Fact]
    public async Task APlatformAdminHasAccessBeforeThereIsAnyOrg()
    {
        (await Central("root", platformAdmin: true)).ShouldBeTrue();
        (await Central("root")).ShouldBeFalse();
    }

    private sealed class CentralService(HttpStatusCode status, string body = "[]") : HttpMessageHandler
    {
        public List<HttpRequestMessage> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private static async Task<bool> Connector(CentralService central, string? authorization = "Bearer caller-token", string? address = "https://central/api/organization/")
    {
        var http = new HttpClient(central) { BaseAddress = address is null ? null : new Uri(address) };
        var check = new ConnectorAccessCheck(http, () => authorization);
        return (await check.CheckAsync(new ModuleAccessRequest(), Ct)).HasAccess;
    }

    [Fact]
    public async Task AConnectorAsksTheCentralServiceForTheCallersOrgs()
    {
        var one = new CentralService(HttpStatusCode.OK, "[{\"key\":\"acme\"}]");

        (await Connector(one)).ShouldBeTrue();

        var asked = one.Asked.ShouldHaveSingleItem();
        asked.RequestUri!.ToString().ShouldBe("https://central/api/organization/orgs");
        asked.Headers.Authorization!.ToString().ShouldBe("Bearer caller-token");
        (await Connector(new CentralService(HttpStatusCode.OK))).ShouldBeFalse();
    }

    [Fact]
    public async Task AConnectorSaysNoToWhomTheCentralServiceRefusesAndNothingWhenItCannotAsk()
    {
        (await Connector(new CentralService(HttpStatusCode.Unauthorized))).ShouldBeFalse();
        (await Connector(new CentralService(HttpStatusCode.Forbidden))).ShouldBeFalse();
        var unasked = new CentralService(HttpStatusCode.OK);
        (await Connector(unasked, authorization: null)).ShouldBeFalse();
        unasked.Asked.ShouldBeEmpty();

        // No answer (an exception): the host leaves the menu.
        await Should.ThrowAsync<HttpRequestException>(() => Connector(new CentralService(HttpStatusCode.BadGateway)));
        await Should.ThrowAsync<ProviderProblemException>(() => Connector(new CentralService(HttpStatusCode.OK), address: null));
    }
}
