using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Stable per-process node identity. Survives logical environment identity unchanged across scale-out.
/// </summary>
public sealed class LocalNodeIdentity : ILocalNodeIdentity
{
    public LocalNodeIdentity(IOptionsMonitor<EnvironmentManagerOptions> options)
    {
        EnvironmentManagerOptions current = options.CurrentValue;
        MachineIdentity = Normalize(Environment.MachineName, "unknown-host");
        InstanceIdentity = Normalize(
            current.NodeInstanceIdentity
            ?? Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID")
            ?? Environment.GetEnvironmentVariable("HOSTNAME")
            ?? Guid.NewGuid().ToString("N"),
            Guid.NewGuid().ToString("N"));

        string material = $"{current.LocalIdentity}|{MachineIdentity}|{InstanceIdentity}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        NodeIdentity = Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant();
    }

    public string NodeIdentity { get; }
    public string MachineIdentity { get; }
    public string InstanceIdentity { get; }

    private static string Normalize(string? value, string fallback)
    {
        string trimmed = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        return trimmed.Length <= 128 ? trimmed : trimmed[..128];
    }
}
