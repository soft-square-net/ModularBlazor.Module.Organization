using System.Text.Json;
using soft.square.net.Organization.Contracts;

namespace soft.square.net.WebApi.Modules.Organization.UnitTests.Contracts;

/// <summary>The link contract grew four optional ids; what an older service wrote and an older reader reads still works.</summary>
public class LinkTenantIdsContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ALinkWithoutTenantIdsReadsWithNullIds()
    {
        var old = """{"id":"3f2c6c1e-7c1b-4d8e-9e0a-0d1d3f6c0001","orgId":"3f2c6c1e-7c1b-4d8e-9e0a-0d1d3f6c0002","fromSeedId":"a","fromUnitId":"3f2c6c1e-7c1b-4d8e-9e0a-0d1d3f6c0003","toSeedId":"b","toUnitId":"3f2c6c1e-7c1b-4d8e-9e0a-0d1d3f6c0004","state":"Active","requestedAt":"2026-12-01T00:00:00+00:00","decidedAt":null,"capabilities":["archive.read"]}""";
        var dto = JsonSerializer.Deserialize<TenantLinkDto>(old, Web)!;
        dto.State.ShouldBe(TenantLinkState.Active);
        (dto.FromDeploymentId, dto.FromTenantId, dto.ToDeploymentId, dto.ToTenantId).ShouldBe((null, null, null, null));
        dto.Allows(LinkCapabilities.ArchiveRead).ShouldBeTrue();
    }

    [Fact]
    public void AnEventWithoutTenantIdsReadsWithNullIdsAndOneWithThemKeepsThem()
    {
        var u = Guid.NewGuid();
        var withIds = new TenantLinkChanged(Guid.NewGuid(), Guid.NewGuid(), "a", u, "b", u, TenantLinkState.Requested,
            FromDeploymentId: "eu-1", FromTenantId: "daily", ToDeploymentId: "eu-2", ToTenantId: "archive");
        var back = JsonSerializer.Deserialize<TenantLinkChanged>(JsonSerializer.Serialize(withIds, Web), Web)!;
        (back.FromDeploymentId, back.FromTenantId, back.ToDeploymentId, back.ToTenantId).ShouldBe(("eu-1", "daily", "eu-2", "archive"));

        var old = JsonSerializer.Deserialize<TenantLinkChanged>(
            $$"""{"linkId":"{{Guid.NewGuid()}}","orgId":"{{Guid.NewGuid()}}","fromSeedId":"a","fromUnitId":"{{u}}","toSeedId":"b","toUnitId":"{{u}}","state":"Requested"}""", Web)!;
        (old.FromTenantId, old.ToTenantId).ShouldBe((null, null));
    }
}
