namespace soft.square.net.Module.Organization.Tests;

/// <summary>
/// Where the pages get their lists from: the platform's permission catalog, Taxonomies' terms (a Section's post categories) and the setting
/// Organization:BaseUrl.
/// </summary>
public class SourcesTests
{
    private const string Catalog = """
        [
          { "moduleId": "shifts", "moduleName": "Shifts", "permissions": [
              { "name": "shifts.manage", "description": "Plan and publish shifts." },
              { "name": "shifts.view" }, { "name": "shifts.view" } ] },
          { "moduleId": "empty", "moduleName": "Empty", "permissions": [] },
          { "moduleId": "organization", "moduleName": "", "permissions": [ { "name": "org.units.manage" }, { "name": "" } ] }
        ]
        """;

    [Fact]
    public void The_catalog_groups_permissions_by_module_and_leaves_out_empty_ones()
    {
        var catalog = PermissionCatalog.Parse(Catalog);

        catalog.Groups.Select(g => g.ModuleName).ShouldBe(["organization", "Shifts"]); // no name: the module id
        catalog.Groups.Single(g => g.ModuleId == "shifts").Permissions.Select(p => p.Name).ShouldBe(["shifts.manage", "shifts.view"]);
        catalog.Describe("shifts.manage").ShouldBe("Plan and publish shifts.");
        catalog.Contains("org.units.manage").ShouldBeTrue();
        catalog.Unknown(["shifts.manage", "newsroom.publish", "newsroom.publish"]).ShouldBe(["newsroom.publish"]);
        PermissionCatalog.Empty.IsEmpty.ShouldBeTrue();
    }

    [Theory]
    [InlineData("shifts.manage", true)]
    [InlineData("org.units.manage", true)]
    [InlineData("content:post.edit_2", true)]
    [InlineData("Shifts.Manage", false)]
    [InlineData("shifts manage", false)]
    [InlineData(".shifts", false)]
    [InlineData("shifts.", false)]
    [InlineData("", false)]
    public void Typed_permission_names_are_lower_case_and_dotted(string name, bool valid)
    {
        PermissionNames.IsValid(name).ShouldBe(valid);
    }

    [Fact]
    public void Term_lookups_ask_only_for_term_ids_in_chunks_of_100_and_parse_the_names()
    {
        SectionCategories.LookupUrls(["12", "sports", "*", "0", "-3", "12", "7"])
            .ShouldBe(["api/taxonomies/terms/lookup?ids=12&ids=7"]);
        SectionCategories.LookupUrls(Enumerable.Range(1, 250).Select(i => i.ToString())).Count.ShouldBe(3);

        var terms = SectionCategories.Parse("""
            [ { "id": 12, "schemeKey": "sections", "schemeName": "Sections", "name": "Sports", "path": "News/Sports" },
              { "id": 7, "schemeKey": "sections", "name": "" }, { "id": 0, "name": "nothing" } ]
            """);
        terms.Select(t => t.Id).ShouldBe(["12", "7"]);
        terms[0].ShouldBe(new SectionTerm("12", "Sports", "News/Sports", "Sections"));
        terms[1].Name.ShouldBe("7"); // no name: the id
    }

    [Theory]
    [InlineData("42", true)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("+4", false)]
    [InlineData("sports", false)]
    [InlineData("*", false)]
    [InlineData("", false)]
    public void A_term_id_is_a_positive_whole_number(string id, bool term)
    {
        SectionCategories.IsTermId(id).ShouldBe(term);
    }

    [Fact]
    public void Toggling_a_category_keeps_the_order_picked()
    {
        var picked = SectionCategories.Toggle([], "12");
        picked = SectionCategories.Toggle(picked, "7");
        picked.ShouldBe(["12", "7"]);
        SectionCategories.Toggle(picked, "12").ShouldBe(["7"]);
    }

    [Fact]
    public void All_categories_stands_alone()
    {
        var all = SectionCategories.Toggle(["12", "7"], SectionCategories.All);
        all.ShouldBe(["*"]);
        SectionCategories.IsAll(all).ShouldBeTrue();
        SectionCategories.Toggle(all, "12").ShouldBe(["12"]);
        SectionCategories.Toggle(all, SectionCategories.All).ShouldBeEmpty();
    }

    [Fact]
    public void Picking_terms_replaces_the_terms_and_keeps_the_unknown_ids()
    {
        // saved: an old Content category id, a removed term, a term; the dialog answers two terms
        var picked = SectionCategories.Picked(["sports", "99", "12"], ["7", "12", "7", " "], new HashSet<string> { "sports", "99" });
        picked.ShouldBe(["7", "12", "sports", "99"]);

        SectionCategories.Picked(["*"], ["7"], new HashSet<string>()).ShouldBe(["7"]); // terms replace the wildcard
        SectionCategories.Picked(["12"], [], new HashSet<string>()).ShouldBeEmpty();   // all unticked
    }

    [Fact]
    public void Term_read_errors_are_told_by_status()
    {
        SectionCategories.Describe(new HttpRequestException("x", null, System.Net.HttpStatusCode.Forbidden)).Text.ShouldContain("403");
        SectionCategories.Describe(new HttpRequestException("x", null, System.Net.HttpStatusCode.NotFound)).Text.ShouldContain("not installed");
        var other = SectionCategories.Describe(new HttpRequestException("x", null, System.Net.HttpStatusCode.BadGateway));
        other.Args.ShouldBe([502]);
        SectionCategories.Describe(new HttpRequestException("down")).Text.ShouldContain("can't be reached");
        SectionCategories.Describe(new System.Text.Json.JsonException()).Text.ShouldContain("not understood");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void No_base_url_uses_the_gateway(string? setting)
    {
        OrganizationEndpoint.From(setting).ShouldBe(OrganizationEndpoint.Gateway);
        OrganizationEndpoint.Gateway.UsesGateway.ShouldBeTrue();
    }

    [Theory]
    [InlineData("https://org.example.com", "https://org.example.com/")]
    [InlineData("https://org.example.com/central", "https://org.example.com/central/")]
    [InlineData(" http://localhost:6080/ ", "http://localhost:6080/")]
    public void An_absolute_base_url_ends_with_a_slash_so_the_relative_routes_go_under_it(string setting, string expected)
    {
        var endpoint = OrganizationEndpoint.From(setting);

        endpoint.UsesGateway.ShouldBeFalse();
        endpoint.Problem.ShouldBeNull();
        endpoint.BaseAddress!.ToString().ShouldBe(expected);
        new Uri(endpoint.BaseAddress, "api/organization/orgs").ToString().ShouldBe(expected + "api/organization/orgs");
    }

    [Theory]
    [InlineData("/api/organization")]
    [InlineData("ftp://org.example.com/")]
    [InlineData("https://org.example.com/?x=1")]
    public void A_bad_base_url_falls_back_to_the_gateway_and_says_why(string setting)
    {
        var endpoint = OrganizationEndpoint.From(setting);

        endpoint.UsesGateway.ShouldBeTrue();
        endpoint.Problem.ShouldNotBeNull();
        endpoint.Problem.ShouldContain(OrganizationEndpoint.SettingKey);
    }

    [Fact]
    public void The_live_topic_is_the_modules_org_kind()
    {
        OrgLive.Topic(Samples.OrgId).ShouldBe("organization:org:000000000000000000000000000000a1");
    }
}
