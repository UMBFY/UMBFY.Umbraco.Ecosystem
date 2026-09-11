using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyPackageRegistryTests
{
    [Fact]
    public void Registers_Lists_And_Orders_Packages_Deterministically()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new FakePackage("UMBFY.Zeta", "Zeta", UmbfyPackageCapabilities.Documentation),
            new FakePackage("UMBFY.Alpha", "Alpha", UmbfyPackageCapabilities.Health),
            new FakePackage("UMBFY.Beta", "Beta", UmbfyPackageCapabilities.None),
        ]);

        IReadOnlyList<UmbfyPackageInfo> packages = registry.GetAll();
        Assert.Equal(3, registry.Count);
        Assert.Equal(["Alpha", "Beta", "Zeta"], packages.Select(package => package.Name).ToArray());
        Assert.True(packages[0].HasCapability(UmbfyPackageCapabilities.Health));
        Assert.True(packages[2].HasCapability(UmbfyPackageCapabilities.Documentation));
    }

    [Fact]
    public void Duplicate_Package_Ids_Are_Rejected()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new UmbfyPackageRegistry(
            [
                new FakePackage("UMBFY.Same", "One", UmbfyPackageCapabilities.None),
                new FakePackage("umbfy.same", "Two", UmbfyPackageCapabilities.None),
            ]));

        Assert.Contains("Duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unknown_Or_Invalid_Package_Lookup_Returns_Null()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new FakePackage("UMBFY.Known", "Known", UmbfyPackageCapabilities.Support),
        ]);

        Assert.NotNull(registry.GetById("UMBFY.Known"));
        Assert.Null(registry.GetById("UMBFY.Missing"));
        Assert.Null(registry.GetById("../etc/passwd"));
        Assert.Null(registry.GetById("UMBFY/Traversal"));
        Assert.False(registry.Contains("missing"));
    }

    [Fact]
    public void Capability_Metadata_Is_Preserved()
    {
        UmbfyPackageInfo info = UmbfyPackageInfo.From(
            new FakePackage(
                "UMBFY.Capable",
                "Capable",
                UmbfyPackageCapabilities.Documentation
                | UmbfyPackageCapabilities.Configuration
                | UmbfyPackageCapabilities.Health
                | UmbfyPackageCapabilities.Support));

        Assert.True(info.HasCapability(UmbfyPackageCapabilities.Documentation));
        Assert.True(info.HasCapability(UmbfyPackageCapabilities.Configuration));
        Assert.True(info.HasCapability(UmbfyPackageCapabilities.Health));
        Assert.True(info.HasCapability(UmbfyPackageCapabilities.Support));
        Assert.False(info.HasCapability(UmbfyPackageCapabilities.Licensing));
    }

    [Fact]
    public void Summary_Counts_Statuses()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new FakePackage("UMBFY.A", "A", UmbfyPackageCapabilities.None, UmbfyPackageStatus.Active),
            new FakePackage("UMBFY.B", "B", UmbfyPackageCapabilities.None, UmbfyPackageStatus.Warning),
            new FakePackage("UMBFY.C", "C", UmbfyPackageCapabilities.None, UmbfyPackageStatus.Error),
            new FakePackage("UMBFY.D", "D", UmbfyPackageCapabilities.None, UmbfyPackageStatus.Disabled),
        ]);

        UmbfyHubSummary summary = UmbfyHubSummary.From(registry, "0.1.0");
        Assert.Equal(4, summary.InstalledPackageCount);
        Assert.Equal(1, summary.ActivePackageCount);
        Assert.Equal(1, summary.WarningPackageCount);
        Assert.Equal(1, summary.ErrorPackageCount);
        Assert.Equal(1, summary.DisabledPackageCount);
        Assert.Equal("0.1.0", summary.HubVersion);
    }

    [Fact]
    public void External_Url_Normalization_Rejects_Unsafe_Values()
    {
        Assert.Equal("https://docs.umbfy.com/media-order/", UmbfyExternalUrl.NormalizeOrNull("https://docs.umbfy.com/media-order/"));
        Assert.Null(UmbfyExternalUrl.NormalizeOrNull("javascript:alert(1)"));
        Assert.Null(UmbfyExternalUrl.NormalizeOrNull("https://user:pass@evil.test/"));
        Assert.Null(UmbfyExternalUrl.NormalizeOrNull("not-a-url"));
    }

    private sealed class FakePackage : IUmbfyPackage
    {
        public FakePackage(
            string id,
            string name,
            UmbfyPackageCapabilities capabilities,
            UmbfyPackageStatus status = UmbfyPackageStatus.Active)
        {
            Id = id;
            Name = name;
            Capabilities = capabilities;
            Status = status;
        }

        public string Id { get; }
        public string Name { get; }
        public string Description => $"{Name} description";
        public string Version => "1.0.0";
        public string? Icon => null;
        public string? DocumentationUrl => null;
        public UmbfyPackageStatus Status { get; }
        public UmbfyPackageCapabilities Capabilities { get; }
    }
}
