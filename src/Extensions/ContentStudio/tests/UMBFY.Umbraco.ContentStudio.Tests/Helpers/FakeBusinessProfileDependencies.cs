using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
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

    public Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(culture))
            throw new BusinessProfileValidationException("Culture is required.");
        string trimmed = culture.Trim();
        if (!Cultures.TryGetValue(trimmed, out string? canonical))
            throw new BusinessProfileValidationException($"Culture '{trimmed}' is not a configured Umbraco language.");
        return Task.FromResult(canonical);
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
