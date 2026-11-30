using System.Reflection;
using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.Share.All;
using soft.square.net.Module.Organization.Components;

namespace soft.square.net.Module.Organization.Tests;

/// <summary>
/// The Organization user picker's contract: callers find it by picker:user (never by id), only users who hold org.read
/// are offered it (others get the host's "platform/pick-user"), and the new person form uses the host's picker by id.
/// </summary>
public sealed class PickPersonDialogTests
{
    private static readonly ClientDialogAttribute Dialog = typeof(PickPersonDialog).GetCustomAttribute<ClientDialogAttribute>()!;

    [Fact]
    public void ItProvidesTheUserPickerToReadersOfTheOrganization()
    {
        Dialog.Id.ShouldBe("Module.Organization/pick-person");
        DialogIds.ModuleOf(Dialog.Id).ShouldBe("Module.Organization");
        Dialog.Provides.ShouldBe([PickerCapabilities.User]);
        Dialog.Permissions.ShouldBe(["org.read"]);
    }

    [Fact]
    public void ReadersGetItFirstAndOthersTheHostsPicker()
    {
        var organization = new ModuleDialogInfo(Dialog.Id, Dialog.Title, Dialog.Provides, Dialog.Permissions);
        var host = new ModuleDialogInfo(MemberField.HostPickerId, null, [PickerCapabilities.User]);

        DialogProviders.Order(PickerCapabilities.User, [organization], [host], Permissions(true, "org.read"))
            .Select(d => d.Id).ShouldBe([Dialog.Id, MemberField.HostPickerId]);
        DialogProviders.Order(PickerCapabilities.User, [organization], [host], Permissions(true, "content.write"))
            .Select(d => d.Id).ShouldBe([MemberField.HostPickerId]);
        DialogProviders.Order(PickerCapabilities.User, [organization], [host], Permissions(false))
            .Select(d => d.Id).ShouldBe([MemberField.HostPickerId]); // not loaded yet: not offered
    }

    private static ModularBlazor.Abstractions.Shell.IUserPermissions Permissions(bool loaded, params string[] held)
    {
        var permissions = Substitute.For<ModularBlazor.Abstractions.Shell.IUserPermissions>();
        permissions.IsLoaded.Returns(loaded);
        permissions.Has(Arg.Any<string>()).Returns(c => held.Contains(c.Arg<string>()));
        return permissions;
    }
}
