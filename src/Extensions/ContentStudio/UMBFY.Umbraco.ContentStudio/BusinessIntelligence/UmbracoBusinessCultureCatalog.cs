using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class UmbracoBusinessCultureCatalog : IBusinessCultureCatalog
{
    private readonly ILanguageService _languages;

    public UmbracoBusinessCultureCatalog(ILanguageService languages)
    {
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
    }

    public async Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(culture))
            throw new BusinessProfileValidationException("Culture is required.");

        string trimmed = culture.Trim();
        if (trimmed.Length > 32)
            throw new BusinessProfileValidationException("Culture must be 32 characters or fewer.");

        IEnumerable<ILanguage> all = await _languages.GetAllAsync().ConfigureAwait(false);
        ILanguage? match = all.FirstOrDefault(l =>
            string.Equals(l.IsoCode, trimmed, StringComparison.OrdinalIgnoreCase));
        if (match is null || string.IsNullOrWhiteSpace(match.IsoCode))
            throw new BusinessProfileValidationException($"Culture '{trimmed}' is not a configured Umbraco language.");

        return match.IsoCode;
    }
}
