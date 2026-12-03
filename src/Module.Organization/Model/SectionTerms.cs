using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace soft.square.net.Module.Organization.Model;

/// <summary>A Taxonomies term as the Section editor shows it: its id (what a Section stores), name, path and scheme.</summary>
public sealed record SectionTerm(string Id, string Name, string? Path = null, string? Scheme = null);

/// <summary>A readable error: an English text (a translation key) and its arguments.</summary>
public sealed record CategoryError(string Text, params object[] Args);

/// <summary>
/// A Section's post categories: Taxonomies term ids (Content's categories are terms, so a post's categories are term ids
/// too), or the wildcard <see cref="All"/>. Picked with the Taxonomies dialog <see cref="PickTerms"/>, opened by id
/// without a reference to that module; names come from its <c>GET api/taxonomies/terms/lookup?ids=…</c> through the
/// gateway, in the user's current tenant.
/// </summary>
public static class SectionCategories
{
    /// <summary>The Taxonomies dialog: <c>{ multiple, selected: [ids] }</c> in, <c>{ ids, terms }</c> out.</summary>
    public const string PickTerms = "Module.Taxonomies/pick-terms";

    /// <summary>Taxonomies' lookup of terms by id (removed ones are left out).</summary>
    public const string LookupUrl = "api/taxonomies/terms/lookup";

    /// <summary>The most ids one lookup request carries.</summary>
    public const int LookupSize = 100;

    /// <summary>
    /// The wildcard a Section stores to serve every category (Multimedia, SEO): <c>["*"]</c>, never with other ids
    /// (<c>UnitCategories.All</c> in Organization.Contracts).
    /// </summary>
    public const string All = "*";

    /// <summary>The selection is the wildcard.</summary>
    public static bool IsAll(IEnumerable<string> selected) => selected.Contains(All, StringComparer.Ordinal);

    /// <summary>The id can be a term's: a positive whole number (a Content category id of old, such as <c>sports</c>, is not).</summary>
    public static bool IsTermId(string id) =>
        int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0;

    /// <summary>
    /// Toggles one id in the selection (kept in the order picked). The wildcard replaces the selection, and picking a
    /// category replaces the wildcard: <c>*</c> always stands alone.
    /// </summary>
    public static List<string> Toggle(IReadOnlyList<string> selected, string id)
    {
        if (selected.Contains(id, StringComparer.Ordinal)) return [.. selected.Where(s => s != id)];
        if (id == All) return [All];
        return [.. selected.Where(s => s != All), id];
    }

    /// <summary>
    /// The selection after the dialog answered <paramref name="picked"/>: the terms picked, in the dialog's order, then
    /// the saved ids it could not show (<paramref name="unknown"/>: not terms, or removed terms), so none is dropped
    /// silently; the wildcard goes.
    /// </summary>
    public static List<string> Picked(IReadOnlyList<string> selected, IEnumerable<string> picked, IReadOnlySet<string> unknown)
    {
        var ids = picked.Where(id => !string.IsNullOrWhiteSpace(id) && id != All).Select(id => id.Trim()).Distinct(StringComparer.Ordinal).ToList();
        ids.AddRange(selected.Where(id => unknown.Contains(id) && !ids.Contains(id, StringComparer.Ordinal)));
        return ids;
    }

    /// <summary>The lookup URLs for the term ids in <paramref name="ids"/> (others are skipped), at most <see cref="LookupSize"/> ids each.</summary>
    public static IReadOnlyList<string> LookupUrls(IEnumerable<string> ids) =>
        [.. ids.Where(IsTermId).Distinct(StringComparer.Ordinal).Chunk(LookupSize)
            .Select(chunk => LookupUrl + "?" + string.Join("&", chunk.Select(id => "ids=" + id)))];

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>The terms of a lookup answer (TermRefDto: id, name, path, schemeKey).</summary>
    public static IReadOnlyList<SectionTerm> Parse(string json) =>
        [.. (JsonSerializer.Deserialize<List<Wire>>(json, Web) ?? [])
            .Where(t => t.Id > 0)
            .Select(t => new SectionTerm(t.Id.ToString(CultureInfo.InvariantCulture),
                string.IsNullOrWhiteSpace(t.Name) ? t.Id.ToString(CultureInfo.InvariantCulture) : t.Name!, t.Path, t.SchemeName ?? t.SchemeKey))];

    /// <summary>
    /// The terms with these ids, by id: the ones Taxonomies knows. Ids that are not term ids are not asked for. Throws
    /// when Taxonomies cannot be read (see <see cref="Describe"/>).
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, SectionTerm>> LoadAsync(Func<HttpClient> gateway, IEnumerable<string> ids,
        CancellationToken ct = default)
    {
        var found = new Dictionary<string, SectionTerm>(StringComparer.Ordinal);
        var urls = LookupUrls(ids);
        if (urls.Count == 0) return found;
        var http = gateway();
        foreach (var url in urls)
        {
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"{(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
            foreach (var term in Parse(await response.Content.ReadAsStringAsync(ct))) found[term.Id] = term;
        }
        return found;
    }

    /// <summary>
    /// What to show when the terms could not be read. HTTP errors are told by their status: in the browser the
    /// exception's own message can be a bare resource name ("net_http_message_not_success_statuscode_reason, 403, Forbidden").
    /// </summary>
    public static CategoryError Describe(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => new(
            "The sign-in was not accepted when reading the Taxonomies terms (401). Sign in again, then try again."),
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => new(
            "You can't read the Taxonomies terms here (403): it needs taxonomies.read in this tenant. The ids are shown instead."),
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => new(
            "The Taxonomies module is not installed in this tenant, so the terms' names can't be shown (404)."),
        HttpRequestException { StatusCode: { } status } => new(
            "The Taxonomies terms could not be read: the server answered {0}. Try again.", (int)status),
        HttpRequestException or OperationCanceledException => new(
            "The Taxonomies terms could not be read: the server can't be reached. Try again."),
        JsonException or NotSupportedException => new(
            "The Taxonomies terms could not be read: the server's answer was not understood. Try again."),
        _ => new("The Taxonomies terms could not be read ({0}). Try again.", error.Message),
    };

    private sealed class Wire
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("path")] public string? Path { get; set; }
        [JsonPropertyName("schemeKey")] public string? SchemeKey { get; set; }
        [JsonPropertyName("schemeName")] public string? SchemeName { get; set; }
    }
}
