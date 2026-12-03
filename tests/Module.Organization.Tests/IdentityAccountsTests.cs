using System.Net;
using System.Text;
using System.Text.Json;

namespace soft.square.net.Module.Organization.Tests;

/// <summary>
/// "New user…" on the People page: the account is invited into the tenant on the identity service's membership admin
/// API (with the user's own token), the answer's set-password link is read, and the person is made from the account
/// (this deployment's issuer + the account's user id). Refusals keep their code, so the page can say what to do.
/// </summary>
public sealed class IdentityAccountsTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>An identity service that answers every call with <paramref name="status"/> and <paramref name="body"/>, and records the calls.</summary>
    private sealed class Service(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Path, string? Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request.Method, request.RequestUri!.PathAndQuery,
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static (IdentityAccounts Accounts, Service Service) Create(HttpStatusCode status, string body)
    {
        var service = new Service(status, body);
        return (new IdentityAccounts(new HttpClient(service) { BaseAddress = new Uri("http://identity.test/") }), service);
    }

    [Fact]
    public async Task It_invites_into_the_tenant_and_reads_the_set_password_link()
    {
        var (accounts, service) = Create(HttpStatusCode.Created,
            """{"userId":"u-1","status":"Invited","newAccount":true,"setPasswordLink":{"url":"http://identity.test/Account/SetPassword?userId=u-1&token=t","expiresAt":"2026-12-06T10:00:00+00:00"}}""");

        var invited = await accounts.InviteAsync("akhbar", " new@example.test ", " New Writer ", IdentityAccounts.MemberRole, Ct);

        invited.UserId.ShouldBe("u-1");
        invited.NewAccount.ShouldBeTrue();
        invited.SetPasswordLink!.Url.ShouldEndWith("/Account/SetPassword?userId=u-1&token=t");
        invited.SetPasswordLink.ExpiresAt.ShouldBe(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));

        var call = service.Calls.ShouldHaveSingleItem();
        call.Method.ShouldBe(HttpMethod.Post);
        call.Path.ShouldBe("/api/admin/tenants/akhbar/members");
        var sent = JsonDocument.Parse(call.Body!).RootElement;
        sent.GetProperty("email").GetString().ShouldBe("new@example.test");
        sent.GetProperty("displayName").GetString().ShouldBe("New Writer");
        sent.GetProperty("role").GetString().ShouldBe("member");
    }

    [Fact]
    public async Task An_existing_account_comes_without_a_link()
    {
        var (accounts, _) = Create(HttpStatusCode.Created, """{"userId":"u-2","status":"Invited","newAccount":false}""");

        var invited = await accounts.InviteAsync("akhbar", "old@example.test", "Old", IdentityAccounts.TenantAdminRole, Ct);

        invited.NewAccount.ShouldBeFalse();
        invited.SetPasswordLink.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict, """{"error":"already_member","message":"x is a member of 'akhbar' already.","userId":"u-3"}""", "already_member", "x is a member of 'akhbar' already.")]
    [InlineData(HttpStatusCode.BadRequest, """{"title":"One or more validation errors occurred.","errors":{"email":["An email address is required."]}}""", "email", "An email address is required.")]
    [InlineData(HttpStatusCode.Forbidden, """{"title":"Forbidden","detail":"Requires the platform-admin role."}""", null, "Requires the platform-admin role.")]
    public async Task A_refusal_keeps_its_code_and_message(HttpStatusCode status, string body, string? code, string message)
    {
        var (accounts, _) = Create(status, body);

        var error = await Should.ThrowAsync<IdentityAccountsException>(() => accounts.InviteAsync("akhbar", "x@example.test", "X", "member", Ct));

        error.Status.ShouldBe(status);
        error.Code.ShouldBe(code);
        error.Message.ShouldBe(message);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    public async Task Only_who_may_list_the_tenants_members_may_create_users(HttpStatusCode status, bool may)
    {
        var (accounts, service) = Create(status, "[]");

        (await accounts.CanInviteAsync("akh bar", Ct)).ShouldBe(may);

        service.Calls.ShouldHaveSingleItem().Path.ShouldBe("/api/admin/tenants/akh%20bar/members");
    }

    [Fact]
    public void The_person_is_the_account_of_this_deployment()
    {
        var person = IdentityAccounts.PersonOf("http://localhost:6090/", new InvitedAccount("u-1", true, null), " New Writer ", " new@example.test ");

        person.Issuer.ShouldBe("http://localhost:6090/");
        person.Subject.ShouldBe("u-1");
        person.DisplayName.ShouldBe("New Writer");
        person.Email.ShouldBe("new@example.test");
    }

    [Theory]
    [InlineData("someone@example.test", true)]
    [InlineData(" someone@example.test ", true)]
    [InlineData("someone", false)]
    [InlineData("@example.test", false)]
    [InlineData("someone@", false)]
    [InlineData("some one@example.test", false)]
    [InlineData(null, false)]
    public void It_checks_the_address_before_calling(string? email, bool ok) => IdentityAccounts.LooksLikeEmail(email).ShouldBe(ok);

    [Fact]
    public void The_people_page_offers_new_user_next_to_add_person()
    {
        var page = File.ReadAllText(Path.Combine(ModuleSource(), "Pages", "People.razor"));

        page.ShouldContain("""L["New user…"]""");
        page.ShouldContain("IdentityAccounts.PersonOf(issuer, invited");
        page.ShouldContain("navigator.clipboard.writeText");
    }

    private static string ModuleSource()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Module.Organization");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("src/Module.Organization was not found above the test output.");
    }
}
