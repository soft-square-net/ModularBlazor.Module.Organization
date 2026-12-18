using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts.Providers;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Modules.Organization.UseCases;
using soft.square.net.WebApi.Modules.Organization.Web;
using soft.square.net.WebApi.Modules.Organization.Web.Configurations;

namespace soft.square.net.WebApi.Modules.Organization.IntegrationTests;

/// <summary>The manifest declares the menu's access check, and each mode registers its own.</summary>
public sealed class MenuAccessRegistration
{
    [Fact]
    public void TheManifestDeclaresTheAccessCheck() =>
        new OrganizationModule().Manifest.Providers.ShouldContain(new ModuleProvider(ProviderContracts.ModuleAccess, MenuAccess.Key));

    [Theory]
    [InlineData("Central")]
    [InlineData("Connector")]
    public void EachModeRegistersItsOwnCheck(string mode)
    {
        var settings = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Organization:Mode"] = mode }).Build();
        var services = new ServiceCollection().AddSingleton(TimeProvider.System).AddServiceConfigs(settings);

        var check = services.Where(d => d.ServiceType == typeof(IModuleAccessCheck)).ShouldHaveSingleItem();

        if (mode == "Central")
        {
            check.ImplementationType.ShouldBe(typeof(CentralAccessCheck)); // its data needs the host: the module tests cover it
            return;
        }
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IModuleAccessCheck>().ShouldBeOfType<ConnectorAccessCheck>().Key.ShouldBe(MenuAccess.Key);
    }
}
