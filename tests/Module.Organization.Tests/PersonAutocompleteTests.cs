using soft.square.net.Module.Organization.Components;
using soft.square.net.WebApi.Modules.Organization.Client;

namespace soft.square.net.Module.Organization.Tests;

/// <summary>
/// Members and admins are added by typing a name (PersonAutocomplete over the org's people), not from a list of every
/// person: the membership form's person and the seed's tenant admins.
/// </summary>
public sealed class PersonAutocompleteTests
{
    private static readonly PersonDto Mona = Person("Mona Manager", "manager@modular.local", "sub-mona");
    private static readonly PersonDto Wafa = Person("Wafa Writer", "writer@modular.local", "sub-wafa");
    private static readonly PersonDto Hoda = Person("هدى سالم", null, "sub-hoda");
    private static readonly IReadOnlyList<PersonDto> People = [Wafa, Hoda, Mona];

    /// <summary>The order the field shows: by name in the user's language.</summary>
    private static readonly PersonDto[] ByName = [.. People.OrderBy(p => p.DisplayName, StringComparer.CurrentCultureIgnoreCase)];

    [Fact]
    public void An_empty_query_lists_everyone_by_name()
    {
        var page = PersonAutocomplete.Search(People, null, 0, 20);

        page.Items.Select(i => i.Text).ShouldBe(ByName.Select(p => p.DisplayName));
        page.Items.Select(i => i.Key).ShouldBe(ByName.Select(p => p.Id.ToString()));
        page.HasMore.ShouldBeFalse();
    }

    [Theory]
    [InlineData("wafa", "Wafa Writer")]
    [InlineData("MANAGER@", "Mona Manager")]
    [InlineData("هدى", "هدى سالم")]
    [InlineData("sub-hoda", "هدى سالم")]
    [InlineData("mona manager", "Mona Manager")]
    public void It_finds_people_by_name_email_or_user_id(string q, string expected) =>
        PersonAutocomplete.Search(People, q, 0, 20).Items.Select(i => i.Text).ShouldBe([expected]);

    [Fact]
    public void It_shows_the_email_or_else_the_user_id_under_the_name()
    {
        PersonAutocomplete.Search(People, "mona", 0, 20).Items.Single().Extra!["detail"].ShouldBe("manager@modular.local");
        PersonAutocomplete.Search(People, "هدى", 0, 20).Items.Single().Extra!["detail"].ShouldBe("sub-hoda");
    }

    [Fact]
    public void It_pages()
    {
        var first = PersonAutocomplete.Search(People, null, 0, 2);
        first.Items.Count.ShouldBe(2);
        first.HasMore.ShouldBeTrue();
        first.Total.ShouldBe(3);
        PersonAutocomplete.Search(People, null, 2, 2).Items.Select(i => i.Text).ShouldBe([ByName[2].DisplayName]);
    }

    [Theory]
    [InlineData("Pages/People.razor", "og-m-person")]
    [InlineData("Pages/Seeds.razor", "ToggleAdmin")]
    public void The_member_and_admin_forms_use_the_autocomplete(string page, string oldControl)
    {
        var text = File.ReadAllText(Path.Combine(ModuleSource(), page));
        text.ShouldContain("<PersonAutocomplete");
        text.ShouldNotContain(oldControl);
    }

    private static PersonDto Person(string name, string? email, string subject) =>
        new() { Id = Guid.NewGuid(), Issuer = "http://localhost:5090/", Subject = subject, DisplayName = name, Email = email };

    private static string ModuleSource()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "Module.Organization");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("src/Module.Organization");
    }
}
