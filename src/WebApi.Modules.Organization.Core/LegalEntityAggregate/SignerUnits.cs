using soft.square.net.Organization.Contracts;
using soft.square.net.WebApi.Modules.Organization.Core.OrgUnitAggregate;

namespace soft.square.net.WebApi.Modules.Organization.Core.LegalEntityAggregate;

/// <summary>
/// Finds the org's Development unit, the default signer unit of a legal entity. Two rules, in order, over the org's units
/// (shallowest first, then by path; the first match wins):
/// <list type="number">
/// <item><see cref="SignerUnitRules.Category"/>: a unit tagged, categorised or typed <c>development</c> (any case).</item>
/// <item><see cref="SignerUnitRules.Name"/>: a unit whose English name has the word "development" or whose Arabic name has "تطوير".</item>
/// </list>
/// </summary>
public static class SignerUnits
{
    public const string Key = "development";

    public static (OrgUnit Unit, string Rule)? Find(IEnumerable<OrgUnit> units)
    {
        var ordered = units.OrderBy(u => u.Depth).ThenBy(u => u.Path, StringComparer.Ordinal).ToList();
        var marked = ordered.FirstOrDefault(u =>
            string.Equals(u.TypeKey, Key, StringComparison.OrdinalIgnoreCase)
            || u.Tags.Any(t => string.Equals(t, Key, StringComparison.OrdinalIgnoreCase))
            || u.CategoryIds.Any(c => string.Equals(c, Key, StringComparison.OrdinalIgnoreCase)));
        if (marked is not null) return (marked, SignerUnitRules.Category);
        var named = ordered.FirstOrDefault(u =>
            System.Text.RegularExpressions.Regex.IsMatch(u.NameEn, @"\bdevelopment\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            || u.NameAr.Contains("تطوير", StringComparison.Ordinal));
        return named is null ? null : (named, SignerUnitRules.Name);
    }
}
