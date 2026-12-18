using System.Net;
using System.Text.Json;
using soft.square.net.WebApi.Contracts.Providers;
using soft.square.net.WebApi.Modules.Organization.Core.OrgAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.PersonAggregate;
using soft.square.net.WebApi.Modules.Organization.Core.TenantSeedAggregate;
using soft.square.net.WebApi.Modules.Organization.UseCases.Orgs;

namespace soft.square.net.WebApi.Modules.Organization.UseCases;

/// <summary>
/// The module's answer to the host's "has this caller any rights here?" (<see cref="IModuleAccessCheck"/>): the host asks
/// when a signed-in user holds none of the Organization permissions, and shows the Organization menu on "yes". Rights
/// here are the central service's own data, so a customer admin, or a person of an org, needs no grant.
/// </summary>
public static class MenuAccess
{
    /// <summary>The key the manifest declares and both checks carry.</summary>
    public const string Key = "organization";
}

/// <summary>Central mode: yes for platform admins and for whoever administers or belongs to an org (the orgs list).</summary>
public sealed class CentralAccessCheck(IOrgAccess access, IReadRepository<Org> orgs, IReadRepository<Person> persons, IReadRepository<TenantSeed> seeds)
    : IModuleAccessCheck
{
    public string Key => MenuAccess.Key;

    public async Task<ModuleAccessResult> CheckAsync(ModuleAccessRequest request, CancellationToken ct = default)
    {
        if (!access.IsSignedIn) return new(false);
        if (access.Caller.IsPlatformAdmin) return new(true); // also before the first org exists
        var seen = await new ListOrgsHandler(access, orgs, persons, seeds).Handle(new ListOrgsQuery(), ct);
        return new(seen.IsSuccess && seen.Value.Count > 0);
    }
}

/// <summary>
/// A deployment that only connects to the central service has no such data: it asks there, as the caller, for the orgs
/// they administer or belong to (the call the module's pages start with). When it cannot ask, it gives no answer, and
/// the host leaves the menu.
/// </summary>
/// <param name="central">The central module route (<c>Organization:CentralUrl</c>), adding no token of its own.</param>
/// <param name="authorization">The request's <c>Authorization</c> header.</param>
public sealed class ConnectorAccessCheck(HttpClient central, Func<string?> authorization) : IModuleAccessCheck
{
    public string Key => MenuAccess.Key;

    public async Task<ModuleAccessResult> CheckAsync(ModuleAccessRequest request, CancellationToken ct = default)
    {
        if (central.BaseAddress is null)
            throw new ProviderProblemException("The central Organization service is not configured (Organization:CentralUrl).");
        if (authorization() is not { Length: > 0 } header) return new(false);

        using var message = new HttpRequestMessage(HttpMethod.Get, "orgs");
        message.Headers.TryAddWithoutValidation("Authorization", header);
        using var response = await central.SendAsync(message, ct);
        // Refused there: the pages would be too.
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return new(false);
        response.EnsureSuccessStatusCode();
        using var list = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), default, ct);
        return new(list.RootElement.GetArrayLength() > 0);
    }
}
