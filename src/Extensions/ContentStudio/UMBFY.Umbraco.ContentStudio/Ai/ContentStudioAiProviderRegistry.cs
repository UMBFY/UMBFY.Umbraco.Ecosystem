using System.Globalization;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai;

/// <summary>
/// Validates registered <see cref="IContentStudioAiProvider"/> instances. Defective providers are isolated so
/// inventory and health keep working.
/// </summary>
public sealed class ContentStudioAiProviderRegistry : IContentStudioAiProviderRegistry
{
    private readonly ILogger<ContentStudioAiProviderRegistry> _logger;
    private readonly object _gate = new();
    private IReadOnlyList<AiProviderDescriptor>? _available;
    private IReadOnlyList<ContentStudioAiProviderRejection>? _rejected;
    private IReadOnlyDictionary<string, IContentStudioAiProvider>? _instances;

    public ContentStudioAiProviderRegistry(
        IEnumerable<IContentStudioAiProvider> providers,
        ILogger<ContentStudioAiProviderRegistry> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        Build(providers?.ToArray() ?? []);
    }

    public IReadOnlyList<AiProviderDescriptor> GetAvailableProviders()
    {
        lock (_gate)
        {
            return _available!;
        }
    }

    public IReadOnlyList<ContentStudioAiProviderRejection> GetRejectedProviders()
    {
        lock (_gate)
        {
            return _rejected!;
        }
    }

    public IContentStudioAiProvider? FindProvider(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId))
        {
            return null;
        }

        lock (_gate)
        {
            return _instances!.TryGetValue(providerId.Trim(), out IContentStudioAiProvider? provider) ? provider : null;
        }
    }

    private void Build(IReadOnlyList<IContentStudioAiProvider> providers)
    {
        var available = new List<AiProviderDescriptor>();
        var instances = new Dictionary<string, IContentStudioAiProvider>(StringComparer.OrdinalIgnoreCase);
        var rejected = new List<ContentStudioAiProviderRejection>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (IContentStudioAiProvider provider in providers)
        {
            try
            {
                if (!TryValidate(provider, seen, out AiProviderDescriptor? descriptor, out string? reason))
                {
                    rejected.Add(new ContentStudioAiProviderRejection(
                        TryGetProviderId(provider),
                        reason ?? "Provider failed validation."));
                    _logger.LogWarning(
                        "Content Studio AI provider rejected: {Reason} (id={ProviderId})",
                        reason,
                        TryGetProviderId(provider) ?? "(unknown)");
                    continue;
                }

                available.Add(descriptor!);
                instances[descriptor!.ProviderId] = provider;
            }
            catch (Exception ex)
            {
                rejected.Add(new ContentStudioAiProviderRejection(
                    TryGetProviderId(provider),
                    "Provider threw during registration validation."));
                _logger.LogError(
                    ex,
                    "Content Studio AI provider threw during discovery (id={ProviderId})",
                    TryGetProviderId(provider) ?? "(unknown)");
            }
        }

        lock (_gate)
        {
            _available = available;
            _rejected = rejected;
            _instances = instances;
        }
    }

    private static bool TryValidate(
        IContentStudioAiProvider provider,
        HashSet<string> seen,
        out AiProviderDescriptor? descriptor,
        out string? reason)
    {
        descriptor = null;
        reason = null;

        string? id = TryGetProviderId(provider);
        if (string.IsNullOrWhiteSpace(id))
        {
            reason = "ProviderId is missing.";
            return false;
        }

        if (!seen.Add(id))
        {
            reason = $"Duplicate ProviderId '{id}'.";
            return false;
        }

        string contract = provider.ContractVersion?.Trim() ?? string.Empty;
        if (!IsCompatibleContract(contract))
        {
            reason = $"Incompatible contract version '{contract}' (expected {ContentStudioAiContractVersions.Current} major).";
            return false;
        }

        AiProviderDescriptor desc;
        try
        {
            desc = provider.GetDescriptor();
        }
        catch (Exception)
        {
            reason = "GetDescriptor threw.";
            return false;
        }

        if (desc is null
            || string.IsNullOrWhiteSpace(desc.ProviderId)
            || !string.Equals(desc.ProviderId, id, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(desc.DisplayName)
            || desc.AuthenticationModes is null
            || desc.Capabilities is null
            || desc.ConfigurationFields is null)
        {
            reason = "Descriptor is incomplete or ProviderId mismatch.";
            return false;
        }

        if (desc.ConfigurationFields.Any(f => f is null || string.IsNullOrWhiteSpace(f.FieldId)))
        {
            reason = "Configuration field descriptors are incomplete.";
            return false;
        }

        if (desc.ConfigurationFields.Any(LooksLikeEmbeddedSecret))
        {
            reason = "Descriptor must not embed credential values.";
            return false;
        }

        descriptor = desc;
        return true;
    }

    private static bool IsCompatibleContract(string contractVersion)
    {
        if (string.IsNullOrWhiteSpace(contractVersion))
        {
            return false;
        }

        string[] parts = contractVersion.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int major))
        {
            return false;
        }

        return major == ContentStudioAiContractVersions.CurrentMajor;
    }

    private static string? TryGetProviderId(IContentStudioAiProvider provider)
    {
        try
        {
            return provider.ProviderId;
        }
        catch
        {
            return null;
        }
    }

    private static bool LooksLikeEmbeddedSecret(AiConfigurationFieldDescriptor field)
    {
        if (field.Kind != AiConfigurationFieldKind.Password)
        {
            // Non-password placeholders that look like keys are suspicious when long opaque strings.
            if (!string.IsNullOrEmpty(field.Placeholder)
                && field.Placeholder.Length > 40
                && field.Placeholder.Any(char.IsLetterOrDigit))
            {
                return true;
            }
        }

        return ContainsSecretLikeValue(field);
    }

    private static bool ContainsSecretLikeValue(AiConfigurationFieldDescriptor field) =>
        (!string.IsNullOrEmpty(field.HelpText) && field.HelpText.Contains("sk-", StringComparison.OrdinalIgnoreCase))
        || (!string.IsNullOrEmpty(field.Placeholder) && field.Placeholder.Contains("sk-", StringComparison.OrdinalIgnoreCase));
}
