using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Modules.Organization.UseCases;
using soft.square.net.WebApi.Modules.Organization.UseCases.Local;

namespace soft.square.net.WebApi.Modules.Organization.UnitTests.UseCases;

/// <summary>
/// The Organization user picker's list (POST local/people/search): only the units the caller may read, the member
/// status and email address from the platform's member search (never decided here), and its failures.
/// </summary>
public sealed class LocalPeopleTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // root (ancestor, not the tenant's) > News (tenant root) > Sports > Football; News > Politics
    private static readonly Guid Root = Guid.NewGuid(), News = Guid.NewGuid(), Sports = Guid.NewGuid(), Football = Guid.NewGuid(), Politics = Guid.NewGuid();

    private readonly IUnitDirectory _units = Substitute.For<IUnitDirectory>();
    private readonly IPeopleDirectory _people = Substitute.For<IPeopleDirectory>();
    private readonly IAccessScopes _access = Substitute.For<IAccessScopes>();
    private readonly IUserSearch _users = Substitute.For<IUserSearch>();
    private readonly TestClock _clock = new();
    private PeopleFilter? _asked;

    public LocalPeopleTests()
    {
        var root = UnitPaths.Root(Root);
        var news = UnitPaths.Child(root, News);
        var sports = UnitPaths.Child(news, Sports);
        _units.ListAsync(Arg.Any<CancellationToken>()).Returns(
        [
            Unit(Root, null, root, inTenant: false), Unit(News, Root, news), Unit(Sports, News, sports),
            Unit(Football, Sports, UnitPaths.Child(sports, Football)), Unit(Politics, News, UnitPaths.Child(news, Politics)),
        ]);
        _people.SearchAsync(Arg.Do<PeopleFilter>(f => _asked = f), Arg.Any<CancellationToken>())
            .Returns((new List<PersonRow> { Row("u-ann", "Ann"), Row("u-bob", "Bob"), Row("u-cy", "Cy") }, true));
        _users.SearchAsync(Arg.Any<UserSearchRequest>(), Arg.Any<CancellationToken>()).Returns(new UserSearchPage(
            [new("u-ann", "Ann", "ann@acme.test", UserStatuses.Active), new("u-bob", "Bob", "bob@acme.test", UserStatuses.Suspended)], false, true));
    }

    private static DirectoryUnitDto Unit(Guid id, Guid? parent, string path, bool inTenant = true) =>
        new(id, Guid.Empty, parent, "section", path, id.ToString("N")[..6], "ع", [], null, [], default, null, 1, inTenant);

    private static PersonRow Row(string subject, string name) => new(subject, name, Sports, "Sports", "الرياضة", "editor", "Editor", "محرر");

    private void Scopes(params string[] scopes) =>
        _access.ScopesAsync(OrganizationPermissions.Read, Arg.Any<CancellationToken>()).Returns(scopes);

    private Task<Result<LocalPeoplePage>> SearchAsync(LocalPeopleRequest request) =>
        new SearchLocalPeopleHandler(_units, _people, _access, _users, _clock).Handle(new SearchLocalPeopleQuery(request), Ct).AsTask();

    [Fact]
    public async Task WithoutOrgReadNothingIsListed()
    {
        Scopes();

        (await SearchAsync(new LocalPeopleRequest())).Status.ShouldBe(ResultStatus.Forbidden);
        await _people.DidNotReceiveWithAnyArgs().SearchAsync(default!, default);
    }

    [Fact]
    public async Task ATenantWideReaderSearchesEveryUnitAndAUnitReaderOnlyTheirSubtree()
    {
        Scopes(AccessScope.Tenant);
        (await SearchAsync(new LocalPeopleRequest(Q: " an ", PositionKey: " editor "))).IsSuccess.ShouldBeTrue();
        _asked!.UnitIds.ShouldBeNull();
        _asked.Q.ShouldBe("an");
        _asked.PositionKey.ShouldBe("editor");
        _asked.Now.ShouldBe(_clock.Now);

        Scopes(UnitScopes.Of(Sports));
        (await SearchAsync(new LocalPeopleRequest())).IsSuccess.ShouldBeTrue();
        _asked!.UnitIds!.ShouldBe([Sports, Football], ignoreOrder: true);
    }

    [Fact]
    public async Task AUnitWithItsSubUnitsIsSearchedOnlyWhereTheCallerMayRead()
    {
        Scopes(UnitScopes.Of(Sports));

        (await SearchAsync(new LocalPeopleRequest(UnitId: News, IncludeSubUnits: true))).IsSuccess.ShouldBeTrue();
        _asked!.UnitIds!.ShouldBe([Sports, Football], ignoreOrder: true); // not News or Politics

        (await SearchAsync(new LocalPeopleRequest(UnitId: Sports))).IsSuccess.ShouldBeTrue();
        _asked!.UnitIds!.ShouldBe([Sports]);

        (await SearchAsync(new LocalPeopleRequest(UnitId: Politics, IncludeSubUnits: true))).Status.ShouldBe(ResultStatus.Forbidden);
        (await SearchAsync(new LocalPeopleRequest(UnitId: Root))).Status.ShouldBe(ResultStatus.NotFound); // an ancestor, not the tenant's
        (await SearchAsync(new LocalPeopleRequest(UnitId: Guid.NewGuid()))).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task TheMemberSearchSaysWhoIsSuspendedOrHasNoAccountAndGivesTheAddresses()
    {
        Scopes(AccessScope.Tenant);

        var page = (await SearchAsync(new LocalPeopleRequest())).Value;

        page.HasMore.ShouldBeTrue();
        page.EmailsIncluded.ShouldBeTrue();
        page.Items.Select(p => (p.UserId, p.Status, p.Email)).ShouldBe(
        [
            ("u-ann", LocalPersonStatus.Active, "ann@acme.test"),
            ("u-bob", LocalPersonStatus.Suspended, "bob@acme.test"),
            ("u-cy", LocalPersonStatus.NoAccount, null),
        ]);
        page.Items[0].UnitNameAr.ShouldBe("الرياضة");
        page.Items[0].PositionNameEn.ShouldBe("Editor");
        await _users.Received(1).SearchAsync(Arg.Is<UserSearchRequest>(r => r.Ids!.SequenceEqual(new[] { "u-ann", "u-bob", "u-cy" }) && r.Take == UserSearchRequest.MaxTake), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddressesAreLeftOutWhenTheMemberSearchDoesNotIncludeThem()
    {
        Scopes(AccessScope.Tenant);
        // Defence in depth: an answer that carries addresses without saying they may be shown is not trusted.
        _users.SearchAsync(Arg.Any<UserSearchRequest>(), Arg.Any<CancellationToken>()).Returns(new UserSearchPage(
            [new("u-ann", "Ann", "ann@acme.test", UserStatuses.Active)], false, false));

        var page = (await SearchAsync(new LocalPeopleRequest())).Value;

        page.EmailsIncluded.ShouldBeFalse();
        page.Items.ShouldAllBe(p => p.Email == null);
    }

    [Fact]
    public async Task TheMemberSearchFailingIsReportedNotGuessed()
    {
        Scopes(AccessScope.Tenant);
        _users.SearchAsync(Arg.Any<UserSearchRequest>(), Arg.Any<CancellationToken>()).Returns<UserSearchPage>(_ => throw new UserNamesUnavailableException("down"));
        (await SearchAsync(new LocalPeopleRequest())).Status.ShouldBe(ResultStatus.Unavailable);

        _users.SearchAsync(Arg.Any<UserSearchRequest>(), Arg.Any<CancellationToken>()).Returns<UserSearchPage>(_ => throw new UnauthorizedAccessException());
        (await SearchAsync(new LocalPeopleRequest())).Status.ShouldBe(ResultStatus.Forbidden);
    }

    [Fact]
    public async Task NoOneFoundAsksTheMemberSearchNothing()
    {
        Scopes(AccessScope.Tenant);
        _people.SearchAsync(Arg.Any<PeopleFilter>(), Arg.Any<CancellationToken>()).Returns((new List<PersonRow>(), false));

        (await SearchAsync(new LocalPeopleRequest(Q: "nobody"))).Value.Items.ShouldBeEmpty();
        await _users.DidNotReceiveWithAnyArgs().SearchAsync(default!, default);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(51, 0)]
    [InlineData(20, -1)]
    public async Task PagesOutsideTheLimitsAreRefused(int take, int skip)
    {
        Scopes(AccessScope.Tenant);
        (await SearchAsync(new LocalPeopleRequest(Take: take, Skip: skip))).Status.ShouldBe(ResultStatus.Invalid);
        (await SearchAsync(new LocalPeopleRequest(Q: new string('x', 101)))).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task PositionsNeedOrgReadSomewhere()
    {
        var handler = new ListLocalPositionsHandler(_people, _access);
        _people.PositionsAsync(Arg.Any<CancellationToken>()).Returns([new LocalPositionDto("editor", "Editor", "محرر")]);

        (await handler.Handle(new ListLocalPositionsQuery(), Ct)).Status.ShouldBe(ResultStatus.Forbidden);

        _access.HasPermissionAsync(OrganizationPermissions.Read, Arg.Any<CancellationToken>()).Returns(true);
        (await handler.Handle(new ListLocalPositionsQuery(), Ct)).Value.Single().Key.ShouldBe("editor");
    }
}
