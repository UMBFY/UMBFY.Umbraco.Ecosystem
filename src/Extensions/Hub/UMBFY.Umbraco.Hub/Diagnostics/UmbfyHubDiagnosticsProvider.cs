using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.Hub.Diagnostics;

/// <summary>Hub self-diagnostics (versions, OS, installed package inventory — no secrets).</summary>
public sealed class UmbfyHubDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IUmbracoVersion? _umbracoVersion;

    public UmbfyHubDiagnosticsProvider(IUmbfyPackageRegistry registry, IServiceProvider services)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        ArgumentNullException.ThrowIfNull(services);
        _umbracoVersion = services.GetService<IUmbracoVersion>();
    }

    public UmbfyHubDiagnosticsProvider(IUmbfyPackageRegistry registry, IUmbracoVersion? umbracoVersion)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _umbracoVersion = umbracoVersion;
    }

    public string PackageId => HubConstants.PackageId;

    public bool HasDiagnostics => true;

    public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<UmbfyPackageInfo> packages = _registry.GetAll();
        string hubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage));
        string umbracoVersion = _umbracoVersion?.SemanticVersion?.ToString()
            ?? typeof(IUmbracoVersion).Assembly.GetName().Version?.ToString()
            ?? "unknown";

        var entries = new List<UmbfyDiagnosticsEntry>
        {
            Entry("hub.version", "Hub version", hubVersion),
            Entry("umbraco.version", "Umbraco version", umbracoVersion),
            Entry("dotnet.version", ".NET version", Environment.Version.ToString()),
            Entry("os.description", "OS", RuntimeInformation.OSDescription),
            Entry("packages.count", "Installed package count", packages.Count.ToString()),
        };

        foreach (UmbfyPackageInfo package in packages)
        {
            entries.Add(Entry(
                $"package.{package.Id}",
                package.Name,
                $"{package.Id}@{package.Version}"));
        }

        return Task.FromResult(new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "UMBFY Hub",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries = entries,
        });
    }

    private static UmbfyDiagnosticsEntry Entry(string key, string label, string value) =>
        new()
        {
            Key = key,
            Label = label,
            Value = value,
            Sensitivity = UmbfyDiagnosticsSensitivity.Public,
        };
}
