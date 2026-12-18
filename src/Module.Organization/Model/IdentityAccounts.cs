using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using soft.square.net.WebApi.Modules.Organization.Client;

namespace soft.square.net.Module.Organization.Model;

/// <summary>The identity service's set-password link: where a new account's user chooses a password, once, until <see cref="ExpiresAt"/>.</summary>
public sealed record SetPasswordLink(string Url, DateTimeOffset ExpiresAt);

/// <summary>The identity service's answer to an invitation.</summary>
/// <param name="NewAccount">True when the address had no account: <see cref="SetPasswordLink"/> is then where its user sets a password.</param>
public sealed record InvitedAccount(string UserId, bool NewAccount, SetPasswordLink? SetPasswordLink);

/// <summary>The identity service refused: its status and error code (e.g. 409 "already_member"), and its message.</summary>
public sealed class IdentityAccountsException(HttpStatusCode status, string? code, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
    public string? Code { get; } = code;
}

/// <summary>
/// "New user…" on the People page: accounts in the identity service (HttpClientNames.Identity, the OIDC authority, with
/// the signed-in user's own token), through its membership admin API. The identity service decides who may: a platform
/// admin, or an admin of the tenant whose token is for that tenant. This module's own permissions do not reach it.
/// <list type="bullet">
/// <item><c>GET api/admin/tenants/{tenant}/members</c>: only to learn whether the caller may (2xx yes, 401/403 no).</item>
/// <item><c>POST api/admin/tenants/{tenant}/members</c> <c>{email, role, displayName}</c>: invites the account into the tenant
/// (an unknown address gets a new account, with a set-password link in the answer; no email is sent yet).</item>
/// </list>
/// </summary>
public sealed class IdentityAccounts(HttpClient identity)
{
    public const string MemberRole = "member";
    public const string TenantAdminRole = "tenant-admin";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string MembersUrl(string tenant) => $"api/admin/tenants/{Uri.EscapeDataString(tenant)}/members";

    /// <summary>The caller's job title on their account in <paramref name="tenant"/>; null when there is none to read.</summary>
    public async Task<string?> MyJobTitleAsync(string tenant, CancellationToken ct = default)
    {
        try
        {
            using var response = await identity.GetAsync($"api/account/me/tenants/{Uri.EscapeDataString(tenant)}", ct);
            if (!response.IsSuccessStatusCode) return null;
            return (await response.Content.ReadFromJsonAsync<MyMember>(Json, ct))?.JobTitle;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private sealed record MyMember(string? JobTitle);

    /// <summary>Whether the caller may create accounts in <paramref name="tenant"/>; false too when the service can not be reached.</summary>
    public async Task<bool> CanInviteAsync(string tenant, CancellationToken ct = default)
    {
        try
        {
            using var response = await identity.GetAsync(MembersUrl(tenant), HttpCompletionOption.ResponseHeadersRead, ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <summary>Invites <paramref name="email"/> into <paramref name="tenant"/>, creating the account when there is none.</summary>
    /// <exception cref="IdentityAccountsException">The identity service refused.</exception>
    public async Task<InvitedAccount> InviteAsync(string tenant, string email, string? displayName, string role, CancellationToken ct = default)
    {
        using var response = await identity.PostAsJsonAsync(MembersUrl(tenant),
            new { email = email.Trim(), role, displayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim() }, Json, ct);
        if (!response.IsSuccessStatusCode) throw await ErrorAsync(response, ct);
        return await response.Content.ReadFromJsonAsync<InvitedAccount>(Json, ct)
            ?? throw new IdentityAccountsException(response.StatusCode, null, "The identity service sent an empty answer.");
    }

    /// <summary>The new person for an invited account: this deployment's issuer and the account's user id.</summary>
    public static CreatePersonRequest PersonOf(string issuer, InvitedAccount account, string displayName, string email) => new()
    {
        Issuer = issuer,
        Subject = account.UserId,
        DisplayName = displayName.Trim(),
        Email = email.Trim(),
    };

    /// <summary>A plausible address (the identity service checks it again).</summary>
    public static bool LooksLikeEmail(string? email) =>
        email?.Trim() is { Length: >= 3 } e && e.IndexOf('@') is > 0 and var at && at < e.Length - 1 && !e.Contains(' ');

    /// <summary>The error code and message of a refusal: <c>{error, message}</c>, a validation problem, or problem details.</summary>
    private static async Task<IdentityAccountsException> ErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string? code = null, message = null;
        try
        {
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                string? Text(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                code = Text("error");
                message = Text("message") ?? Text("detail") ?? Text("title");
                if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                {
                    var first = errors.EnumerateObject().FirstOrDefault();
                    code ??= first.Name;
                    var texts = errors.EnumerateObject().SelectMany(p => p.Value.EnumerateArray()).Select(x => x.GetString());
                    message = string.Join(" ", texts.Where(t => !string.IsNullOrWhiteSpace(t)));
                }
            }
        }
        catch (JsonException) { /* not JSON */ }
        return new IdentityAccountsException(response.StatusCode, code, string.IsNullOrWhiteSpace(message) ? response.ReasonPhrase ?? "" : message);
    }
}
