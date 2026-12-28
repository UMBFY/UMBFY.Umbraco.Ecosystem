using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class FakeWebsiteRootValidator : IBusinessWebsiteRootValidator
{
    public HashSet<Guid> ValidRoots { get; } = [];
    public HashSet<Guid> InvalidRoots { get; } = [];

    public Task EnsureWebsiteRootAsync(Guid siteRootKey, CancellationToken cancellationToken = default)
    {
        if (siteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");
        if (InvalidRoots.Contains(siteRootKey) || (ValidRoots.Count > 0 && !ValidRoots.Contains(siteRootKey)))
            throw new BusinessProfileValidationException("siteRootKey must identify a website root document.");
        return Task.CompletedTask;
    }
}

internal sealed class FakeCultureCatalog : IBusinessCultureCatalog
{
    public Dictionary<string, string> Cultures { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] = "en-US",
        ["da-DK"] = "da-DK",
    };

    public HashSet<string> DeniedCultures { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Per-user culture denials keyed by principal key.</summary>
    public Dictionary<Guid, HashSet<string>> UserDeniedCultures { get; } = new();
    public bool AllowAllCulturesSentinel { get; set; } = true;
    public Dictionary<Guid, HashSet<string>> SiteCultures { get; } = [];

    public Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(culture))
            throw new BusinessProfileValidationException("Culture is required.");
        string trimmed = culture.Trim();
        if (!Cultures.TryGetValue(trimmed, out string? canonical))
            throw new BusinessProfileValidationException($"Culture '{trimmed}' is not a configured Umbraco language.");
        return Task.FromResult(canonical);
    }

    public Task EnsureUserMayAccessCultureAsync(
        IUser user,
        string culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(culture)
            || string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
        {
            if (!AllowAllCulturesSentinel)
            {
                throw new BusinessProfileForbiddenException(
                    "Access to all languages is required for culture-invariant (all-cultures) operations.");
            }

            return Task.CompletedTask;
        }

        if (DeniedCultures.Contains(culture))
        {
            throw new BusinessProfileForbiddenException($"Language permission is required for culture '{culture}'.");
        }

        if (UserDeniedCultures.TryGetValue(user.Key, out HashSet<string>? denied)
            && denied.Contains(culture))
        {
            throw new BusinessProfileForbiddenException($"Language permission is required for culture '{culture}'.");
        }

        return Task.CompletedTask;
    }

    public Task EnsureCultureAllowedForSiteAsync(
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default)
    {
        if (!SiteCultures.TryGetValue(siteRootKey, out HashSet<string>? allowed) || allowed.Count == 0)
            return Task.CompletedTask;

        if (string.IsNullOrEmpty(culture)
            || string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
        {
            throw new BusinessProfileValidationException(
                "A specific culture is required when the website root has assigned domain languages.");
        }

        if (!allowed.Contains(culture))
        {
            throw new BusinessProfileValidationException(
                $"Culture '{culture}' is not configured for the selected website root.");
        }

        return Task.CompletedTask;
    }
}

internal sealed class FakeBrandMediaValidator : IBusinessBrandMediaValidator
{
    public HashSet<Guid> Existing { get; } = [];
    public HashSet<Guid> Denied { get; } = [];

    public Task EnsureWritableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default)
    {
        foreach (Guid key in logoMediaKeys.Distinct())
        {
            if (key == Guid.Empty)
                throw new BusinessProfileValidationException("Logo media keys must be non-empty Guids.");
            if (!Existing.Contains(key))
                throw new BusinessProfileValidationException($"Logo media '{key}' was not found.");
            if (Denied.Contains(key))
                throw new BusinessProfileForbiddenException($"Browse permission is required on logo media '{key}'.");
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> FilterReadableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<Guid>>(
            logoMediaKeys.Where(k => k != Guid.Empty && Existing.Contains(k) && !Denied.Contains(k)).Distinct().ToArray());
    }
}

internal sealed class FakeKnowledgeContentValidator : IBusinessKnowledgeContentValidator
{
    public HashSet<Guid> Existing { get; } = [];
    public HashSet<Guid> DeniedBrowse { get; } = [];
    public Dictionary<Guid, Guid> ContentToSiteRoot { get; } = [];
    public Dictionary<Guid, HashSet<string>> AvailableCultures { get; } = [];
    public int CallCount { get; private set; }
    /// <summary>When &gt; 0, browse is denied once CallCount exceeds this value (simulates mid-job revocation).</summary>
    public int DenyBrowseAfterCalls { get; set; }

    public Task EnsureContentScopedToSiteAsync(
        IUser user,
        Guid contentKey,
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        CallCount++;
        if (contentKey == Guid.Empty)
            throw new BusinessProfileValidationException("contentKey is required.");
        if (!Existing.Contains(contentKey))
            throw new BusinessProfileValidationException("contentKey does not identify a content document.");
        if (DeniedBrowse.Contains(contentKey)
            || (DenyBrowseAfterCalls > 0 && CallCount > DenyBrowseAfterCalls))
        {
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge content node.");
        }

        if (!ContentToSiteRoot.TryGetValue(contentKey, out Guid root) || root != siteRootKey)
            throw new BusinessProfileForbiddenException("Knowledge content must belong to the declared website root.");

        if (!string.IsNullOrEmpty(culture)
            && AvailableCultures.TryGetValue(contentKey, out HashSet<string>? available)
            && available.Count > 0
            && !available.Contains(culture))
        {
            throw new BusinessProfileValidationException(
                $"Culture '{culture}' is not available on the knowledge content node.");
        }

        return Task.CompletedTask;
    }
}
