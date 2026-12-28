using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class UmbracoBusinessCultureCatalog : IBusinessCultureCatalog
{
    private readonly ILanguageService _languages;
    private readonly IDomainService _domains;
    private readonly ILogger<UmbracoBusinessCultureCatalog> _logger;

    public UmbracoBusinessCultureCatalog(
        ILanguageService languages,
        IDomainService domains,
        ILogger<UmbracoBusinessCultureCatalog> logger)
    {
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _domains = domains ?? throw new ArgumentNullException(nameof(domains));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<string> NormalizeConfiguredCultureAsync(string culture, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(culture))
            throw new BusinessProfileValidationException("Culture is required.");

        string trimmed = culture.Trim();
        if (trimmed.Length > 32)
            throw new BusinessProfileValidationException("Culture must be 32 characters or fewer.");

        ILanguage match = await FindLanguageAsync(trimmed).ConfigureAwait(false)
            ?? throw new BusinessProfileValidationException($"Culture '{trimmed}' is not a configured Umbraco language.");
        return match.IsoCode;
    }

    public async Task EnsureUserMayAccessCultureAsync(
        IUser user,
        string culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            if (string.IsNullOrEmpty(culture)
                || string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
            {
                if (!UserHasAccessToAllLanguages(user))
                {
                    throw new BusinessProfileForbiddenException(
                        "Access to all languages is required for culture-invariant (all-cultures) operations.");
                }

                return;
            }

            ILanguage language = await FindLanguageAsync(culture).ConfigureAwait(false)
                ?? throw new BusinessProfileValidationException($"Culture '{culture}' is not a configured Umbraco language.");

            if (!UserMayAccessLanguage(user, language))
            {
                throw new BusinessProfileForbiddenException(
                    $"Language permission is required for culture '{language.IsoCode}'.");
            }
        }
        catch (BusinessProfileServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Fail closed: Umbraco 17/18 expose language grants on user groups; if group/language
            // resolution throws, deny rather than assume access.
            _logger.LogWarning(ex, "Content Studio culture authorization failed for culture {Culture}", culture);
            throw new BusinessProfileForbiddenException(
                "Language permission could not be established for the requested culture.");
        }
    }

    public async Task EnsureCultureAllowedForSiteAsync(
        Guid siteRootKey,
        string culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (siteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        try
        {
            IEnumerable<IDomain> assigned = await _domains.GetAssignedDomainsAsync(siteRootKey, includeWildcards: true)
                .ConfigureAwait(false);
            var siteCultures = assigned
                .Select(d => d.LanguageIsoCode)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            // No domain languages configured for this root → installation-wide languages apply.
            if (siteCultures.Length == 0)
                return;

            if (string.IsNullOrEmpty(culture)
                || string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
            {
                // All-cultures against a domain-restricted site is not expressible as a single domain language.
                throw new BusinessProfileValidationException(
                    "A specific culture is required when the website root has assigned domain languages.");
            }

            if (!siteCultures.Contains(culture, StringComparer.OrdinalIgnoreCase))
            {
                throw new BusinessProfileValidationException(
                    $"Culture '{culture}' is not configured for the selected website root.");
            }
        }
        catch (BusinessProfileServiceException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Studio site-culture check failed for site {SiteRootKey}", siteRootKey);
            throw new BusinessProfileForbiddenException(
                "Site language configuration could not be established for the requested culture.");
        }
    }

    private async Task<ILanguage?> FindLanguageAsync(string culture)
    {
        IEnumerable<ILanguage> all = await _languages.GetAllAsync().ConfigureAwait(false);
        return all.FirstOrDefault(l =>
            string.Equals(l.IsoCode, culture, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(l.IsoCode));
    }

    private static bool UserHasAccessToAllLanguages(IUser user)
    {
        IReadOnlyUserGroup[] groups = user.Groups?.ToArray() ?? [];
        if (groups.Length == 0)
            return false;

        return groups.Any(g => g.HasAccessToAllLanguages);
    }

    private static bool UserMayAccessLanguage(IUser user, ILanguage language)
    {
        IReadOnlyUserGroup[] groups = user.Groups?.ToArray() ?? [];
        if (groups.Length == 0)
            return false;

        foreach (IReadOnlyUserGroup group in groups)
        {
            if (group.HasAccessToAllLanguages)
                return true;

            IEnumerable<int>? allowed = group.AllowedLanguages;
            if (allowed is null)
                continue;

            if (allowed.Contains(language.Id))
                return true;
        }

        return false;
    }
}
