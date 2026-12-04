using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Scoring;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;

namespace UMBFY.Umbraco.ContentStudio.Health.Rules;

internal static class RuleHelpers
{
    public static bool IsExplicitNone(SemanticPropertyMapping mapping) =>
        mapping.Confidence == SemanticMappingConfidence.ExplicitNone;

    public static bool IsUnmappedForAssessment(SemanticPropertyMapping mapping) =>
        mapping.Confidence is SemanticMappingConfidence.Unmapped or SemanticMappingConfidence.Ambiguous
        || (mapping.PropertyAlias is null && mapping.Confidence != SemanticMappingConfidence.ExplicitNone)
        || mapping.Status == SemanticMappingStatus.Broken;

    public static ContentHealthFinding Result(
        IContentHealthRule rule,
        string status,
        string title,
        string explanation,
        string remediation,
        string? propertyAlias = null,
        string? blockPath = null,
        string? evidence = null) =>
        new()
        {
            RuleId = rule.RuleId,
            RuleVersion = rule.RuleVersion,
            Category = rule.Category,
            Severity = rule.Severity,
            Status = status,
            Title = title,
            Explanation = explanation,
            Remediation = remediation,
            PropertyAlias = propertyAlias,
            BlockPath = blockPath,
            EvidenceSummary = evidence,
            ScoreWeight = 1,
        };

    public static string? AsText(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is string s)
        {
            return s.Trim();
        }

        return value.ToString()?.Trim();
    }

    public static bool IsBlank(object? value)
    {
        string? text = AsText(value);
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        // Common empty JSON / picker payloads.
        if (text is "[]" or "{}" or "null")
        {
            return true;
        }

        return false;
    }

    public static int WordCount(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        string plain = Regex.Replace(text, "<[^>]+>", " ");
        return plain.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;
    }

    public static bool LooksUtility(string documentTypeAlias, string contentName)
    {
        string hay = $"{documentTypeAlias} {contentName}";
        return ScoringPolicy.UtilityDocumentTypeHints.Any(h => hay.Contains(h, StringComparison.OrdinalIgnoreCase));
    }
}

public sealed class MandatoryPropertyFilledRule : IContentHealthRule
{
    public string RuleId => "content.mandatory-filled";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.ContentQuality;
    public string Severity => ContentHealthSeverity.Critical;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        List<string> missing = [];
        foreach (PropertyCapability property in context.DocumentType.Properties.Where(p => p.Mandatory))
        {
            if (!context.IsPropertyReadable(property.Alias))
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                    "Mandatory properties not fully readable",
                    "One or more mandatory properties are outside the current permission scope.",
                    "Ask an administrator for browse access to the restricted properties.",
                    property.Alias);
            }

            if (!property.Supported)
            {
                continue; // unknown editors → not guessed
            }

            if (RuleHelpers.IsBlank(context.GetPropertyValue(property.Alias)))
            {
                missing.Add(property.Alias);
            }
        }

        if (missing.Count == 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
                "Mandatory properties filled",
                "All supported mandatory properties have values.",
                "No action required.");
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
            "Missing mandatory content",
            "Supported mandatory properties are empty.",
            "Fill the mandatory properties in the content editor, then reassess.",
            evidence: string.Join(", ", missing.Take(12)));
    }
}

public sealed class ExpectedMainContentRule : IContentHealthRule
{
    public string RuleId => "content.main-content-present";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.ContentQuality;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        if (RuleHelpers.LooksUtility(context.DocumentTypeAlias, context.ContentName))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Main content not required for utility page",
                "Contact, thank-you, redirect and similar utility pages are not scored for long-form body content.",
                "No action required for this rule.");
        }

        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.MainContent);
        if (RuleHelpers.IsExplicitNone(mapping))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Main content intentionally unmapped",
                mapping.Reason,
                "No action required; this type was marked as having no main content property.");
        }

        if (RuleHelpers.IsUnmappedForAssessment(mapping))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "Main content mapping unknown",
                mapping.Reason,
                "Provide explicit semantic mapping for main content, or leave unassessed.");
        }

        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "Main content mapping unknown",
                mapping.Reason,
                "Provide explicit semantic mapping for main content, or leave unassessed.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "Main content not readable",
                "The mapped main content property is outside the current permission scope.",
                "Request browse access for this property.",
                mapping.PropertyAlias);
        }

        object? value = context.GetPropertyValue(mapping.PropertyAlias);
        if (RuleHelpers.IsBlank(value))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Main content empty",
                $"Mapped main content property '{mapping.PropertyAlias}' ({mapping.Confidence}) is empty.",
                "Add primary page content, or mark the page as a utility type if appropriate.",
                mapping.PropertyAlias,
                evidence: mapping.Confidence);
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Main content present",
            $"Mapped main content property '{mapping.PropertyAlias}' has a value ({mapping.Confidence}).",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class ThinContentAdvisoryRule : IContentHealthRule
{
    public string RuleId => "content.thin-content-advisory";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.ContentQuality;
    public string Severity => ContentHealthSeverity.Advisory;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        if (RuleHelpers.LooksUtility(context.DocumentTypeAlias, context.ContentName))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Thin-content check skipped for utility page",
                "Short utility pages are expected.",
                "No action required.");
        }

        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.MainContent);
        if (mapping.Confidence != SemanticMappingConfidence.Explicit || mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Thin-content check requires explicit main-content mapping",
                "Advisory word-count only runs when main content is explicitly mapped, to avoid false positives.",
                "Add an explicit main-content mapping if you want this advisory.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "Main content not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        int words = RuleHelpers.WordCount(RuleHelpers.AsText(context.GetPropertyValue(mapping.PropertyAlias)));
        if (words < ScoringPolicy.ThinContentAdvisoryWordFloor)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Possibly thin main content",
                $"Explicitly mapped main content has about {words} words (advisory floor {ScoringPolicy.ThinContentAdvisoryWordFloor}).",
                "Expand substantive content if this page is meant to be long-form; ignore for intentionally short pages.",
                mapping.PropertyAlias,
                evidence: $"words={words}");
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Main content length looks adequate",
            $"About {words} words in explicitly mapped main content.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class SeoTitlePresentRule : IContentHealthRule
{
    public string RuleId => "seo.title-present";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.SeoTitle);
        if (RuleHelpers.IsExplicitNone(mapping))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Role intentionally unmapped", mapping.Reason,
                "No action required for this intentionally unmapped role.");
        }

        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "SEO title mapping unknown", mapping.Reason,
                "Map an SEO title property explicitly, or leave unassessed.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "SEO title not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        if (RuleHelpers.IsBlank(context.GetPropertyValue(mapping.PropertyAlias)))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Missing SEO title",
                $"Mapped SEO title '{mapping.PropertyAlias}' ({mapping.Confidence}) is empty. This assesses configured metadata, not public HTML output.",
                "Enter an editorial SEO title in the mapped property.",
                mapping.PropertyAlias,
                evidence: mapping.Confidence);
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "SEO title present",
            $"Mapped SEO title '{mapping.PropertyAlias}' has a value ({mapping.Confidence}). Configured metadata only — not rendered SERP output.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class SeoDescriptionPresentRule : IContentHealthRule
{
    public string RuleId => "seo.description-present";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.SeoDescription);
        if (RuleHelpers.IsExplicitNone(mapping))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Role intentionally unmapped", mapping.Reason,
                "No action required for this intentionally unmapped role.");
        }

        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "SEO description mapping unknown", mapping.Reason,
                "Map a meta description property explicitly, or leave unassessed.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "SEO description not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        if (RuleHelpers.IsBlank(context.GetPropertyValue(mapping.PropertyAlias)))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Missing meta description",
                $"Mapped SEO description '{mapping.PropertyAlias}' ({mapping.Confidence}) is empty. Configured metadata only.",
                "Enter an editorial meta description.",
                mapping.PropertyAlias,
                evidence: mapping.Confidence);
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Meta description present",
            $"Mapped SEO description '{mapping.PropertyAlias}' has a value ({mapping.Confidence}).",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class SeoTitleLengthRule : IContentHealthRule
{
    public string RuleId => "seo.title-length-advisory";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Advisory;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.SeoTitle);
        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "SEO title length not assessed", "No SEO title mapping.", "Map SEO title to enable this advisory.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "SEO title not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        string? text = RuleHelpers.AsText(context.GetPropertyValue(mapping.PropertyAlias));
        if (string.IsNullOrWhiteSpace(text))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "SEO title length skipped", "Title is empty; presence rule covers that.", "Fill the title first.",
                mapping.PropertyAlias);
        }

        int len = text.Length;
        bool outOfRange = len < ScoringPolicy.SeoTitleAdvisoryMinChars || len > ScoringPolicy.SeoTitleAdvisoryMaxChars;
        if (outOfRange)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "SEO title length outside advisory range",
                $"Title is {len} characters. Advisory range is {ScoringPolicy.SeoTitleAdvisoryMinChars}–{ScoringPolicy.SeoTitleAdvisoryMaxChars} (not a search-engine hard limit).",
                "Shorten or expand the editorial title for clarity; this is guidance only.",
                mapping.PropertyAlias,
                evidence: $"chars={len}");
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "SEO title length within advisory range",
            $"Title is {len} characters.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class SeoDescriptionLengthRule : IContentHealthRule
{
    public string RuleId => "seo.description-length-advisory";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Advisory;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.SeoDescription);
        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "SEO description length not assessed", "No mapping.", "Map SEO description to enable this advisory.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "SEO description not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        string? text = RuleHelpers.AsText(context.GetPropertyValue(mapping.PropertyAlias));
        if (string.IsNullOrWhiteSpace(text))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "SEO description length skipped", "Description empty.", "Fill the description first.",
                mapping.PropertyAlias);
        }

        int len = text.Length;
        bool outOfRange = len < ScoringPolicy.SeoDescriptionAdvisoryMinChars
                          || len > ScoringPolicy.SeoDescriptionAdvisoryMaxChars;
        if (outOfRange)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Meta description length outside advisory range",
                $"Description is {len} characters. Advisory range is {ScoringPolicy.SeoDescriptionAdvisoryMinChars}–{ScoringPolicy.SeoDescriptionAdvisoryMaxChars}.",
                "Adjust length for clarity; not a hard SERP limit.",
                mapping.PropertyAlias,
                evidence: $"chars={len}");
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Meta description length within advisory range",
            $"Description is {len} characters.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class DuplicateSeoTitleRule : IContentHealthRule
{
    public string RuleId => "seo.duplicate-title-in-scope";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.SeoTitle);
        if (RuleHelpers.IsExplicitNone(mapping))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Role intentionally unmapped", mapping.Reason,
                "No action required for this intentionally unmapped role.");
        }

        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "Duplicate title check unmapped", mapping.Reason, "Map SEO title to enable duplicate detection.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "SEO title not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        string? title = RuleHelpers.AsText(context.GetPropertyValue(mapping.PropertyAlias));
        if (string.IsNullOrWhiteSpace(title))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Duplicate title check skipped", "Title empty.", "Fill the title first.", mapping.PropertyAlias);
        }

        if (context.SiblingSeoTitleCounts.Count == 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                "Duplicate title scope unavailable",
                "No in-request sibling title index was provided for this assessment.",
                "Re-run a site-scoped assessment to compare titles within the authorized scan window.",
                mapping.PropertyAlias);
        }

        string key = title.ToLowerInvariant();
        int count = context.SiblingSeoTitleCounts.TryGetValue(key, out int c) ? c : 1;
        if (count > 1)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Duplicate SEO title in assessment scope",
                $"Title appears {count} times among assessed pages in the current authorization/scan scope.",
                "Make titles unique within the site where practical.",
                mapping.PropertyAlias,
                evidence: $"count={count}");
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "SEO title unique in assessment scope",
            "No duplicate title found among assessed siblings in this request.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class CanonicalUrlRule : IContentHealthRule
{
    public string RuleId => "seo.canonical-url";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.SeoReadiness;
    public string Severity => ContentHealthSeverity.Advisory;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        SemanticPropertyMapping mapping = context.ResolveRole(SemanticRole.CanonicalUrl);
        if (mapping.PropertyAlias is null)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "Canonical URL not mapped",
                "No canonical property mapping; rule skipped rather than guessed.",
                "Map a canonical URL property if the site uses one.");
        }

        if (!context.IsPropertyReadable(mapping.PropertyAlias))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                "Canonical URL not readable", mapping.Reason, "Request browse access.", mapping.PropertyAlias);
        }

        string? value = RuleHelpers.AsText(context.GetPropertyValue(mapping.PropertyAlias));
        if (string.IsNullOrWhiteSpace(value))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
                "Canonical URL empty (allowed)",
                "Empty canonical often means 'use self'. Configured value only — not rendered markup.",
                "Set an absolute https URL only when intentionally overriding.",
                mapping.PropertyAlias);
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Canonical URL invalid",
                $"Value '{value}' is not an absolute http(s) URL.",
                "Use a full https URL or clear the field to use the default page URL.",
                mapping.PropertyAlias,
                evidence: value);
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Canonical URL looks valid",
            "Absolute http(s) URL configured.",
            "No action required.",
            mapping.PropertyAlias);
    }
}

public sealed class MediaAltTextRule : IContentHealthRule
{
    public string RuleId => "a11y.image-alt-text";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.AccessibilityMedia;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        List<PropertyCapability> mediaProps = context.DocumentType.Properties
            .Where(p => p.Kind == PropertyEditorKind.MediaPicker && p.Supported)
            .ToList();

        if (mediaProps.Count == 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "No assessable media pickers",
                "This document type has no supported media picker properties.",
                "No action required.");
        }

        SemanticPropertyMapping altMapping = context.ResolveRole(SemanticRole.ImageAltText);
        List<string> missingAlt = [];
        foreach (PropertyCapability media in mediaProps)
        {
            if (!context.IsPropertyReadable(media.Alias))
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                    "Media property not readable", "Permission blocked for a media picker.", "Request browse access.",
                    media.Alias);
            }

            if (RuleHelpers.IsBlank(context.GetPropertyValue(media.Alias)))
            {
                continue; // empty picker → covered by missing media rule separately if mandatory
            }

            // Without media item field access, dedicated alt property is the only safe check.
            if (altMapping.PropertyAlias is null)
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                    "Image alternative text unassessable",
                    "Media is selected but no explicit/suggested alt-text property is mapped. Decorative images may intentionally omit alt.",
                    "Map an alt-text property for meaningful images, or mark images decorative in editorial process.",
                    media.Alias);
            }

            if (!context.IsPropertyReadable(altMapping.PropertyAlias))
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                    "Alt text property not readable", altMapping.Reason, "Request browse access.", altMapping.PropertyAlias);
            }

            if (RuleHelpers.IsBlank(context.GetPropertyValue(altMapping.PropertyAlias)))
            {
                missingAlt.Add($"{media.Alias}/{altMapping.PropertyAlias}");
            }
        }

        if (missingAlt.Count > 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Missing alternative text for selected media",
                "Media is present but the mapped alt-text property is empty. Not a full WCAG audit.",
                "Add concise alternative text for meaningful images; leave empty only for decorative images after editorial review.",
                evidence: string.Join(", ", missingAlt));
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Mapped alternative text present where media selected",
            "Selected media pickers have corresponding alt text values where mapped.",
            "No action required. This is not a WCAG compliance claim.");
    }
}

public sealed class LinkLabelRule : IContentHealthRule
{
    public string RuleId => "a11y.link-labels";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.AccessibilityMedia;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        List<PropertyCapability> linkProps = context.DocumentType.Properties
            .Where(p => p.Kind == PropertyEditorKind.MultiUrlPicker && p.Supported)
            .ToList();

        if (linkProps.Count == 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "No multi-URL pickers", "No supported Multi URL Picker properties on this type.", "No action required.");
        }

        List<string> issues = [];
        foreach (PropertyCapability property in linkProps)
        {
            if (!context.IsPropertyReadable(property.Alias))
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                    "Link property not readable", "Permission blocked.", "Request browse access.", property.Alias);
            }

            object? raw = context.GetPropertyValue(property.Alias);
            if (RuleHelpers.IsBlank(raw))
            {
                continue;
            }

            string? text = RuleHelpers.AsText(raw);
            if (text is null)
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(text);
                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                {
                    return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                        "Link payload format unknown",
                        "Multi URL Picker value was not a JSON array.",
                        "Re-save the links in the editor or leave unassessed.",
                        property.Alias);
                }

                foreach (JsonElement item in doc.RootElement.EnumerateArray())
                {
                    string name = item.TryGetProperty("name", out JsonElement n) ? n.GetString() ?? "" : "";
                    string url = item.TryGetProperty("url", out JsonElement u) ? u.GetString() ?? "" : "";
                    string udi = item.TryGetProperty("udi", out JsonElement d) ? d.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(name))
                    {
                        issues.Add($"{property.Alias}: empty link name");
                    }

                    if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(udi))
                    {
                        issues.Add($"{property.Alias}: empty link destination");
                    }
                }
            }
            catch (JsonException)
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                    "Link payload not parseable",
                    "Could not parse Multi URL Picker JSON.",
                    "Inspect the property value in the editor.",
                    property.Alias);
            }
        }

        if (issues.Count > 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Link labels or destinations incomplete",
                "One or more Multi URL Picker entries lack a name or destination.",
                "Add accessible link text and a valid internal or external destination.",
                evidence: string.Join("; ", issues.Take(8)));
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Link labels and destinations present",
            "Assessable Multi URL Picker entries include names and destinations.",
            "No action required.");
    }
}

public sealed class BlockGridRequiredContentRule : IContentHealthRule
{
    public string RuleId => "structure.block-required-content";
    public string RuleVersion => "1";
    public string Category => ContentHealthCategory.StructureTrust;
    public string Severity => ContentHealthSeverity.Warning;

    public ContentHealthFinding Evaluate(ContentAssessmentContext context)
    {
        List<PropertyCapability> blocks = context.DocumentType.Properties
            .Where(p => p.Supported && p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList)
            .ToList();

        if (blocks.Count == 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.NotApplicable,
                "No supported block editors", "No Block Grid/List properties to inspect.", "No action required.");
        }

        List<string> issues = [];
        int inspected = 0;
        foreach (PropertyCapability property in blocks)
        {
            if (!context.IsPropertyReadable(property.Alias))
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.PermissionRestricted,
                    "Block property not readable", "Permission blocked.", "Request browse access.", property.Alias);
            }

            if (property.Mandatory && RuleHelpers.IsBlank(context.GetPropertyValue(property.Alias)))
            {
                issues.Add($"{property.Alias}: mandatory block editor empty");
                continue;
            }

            object? raw = context.GetPropertyValue(property.Alias);
            if (RuleHelpers.IsBlank(raw))
            {
                continue;
            }

            string? json = RuleHelpers.AsText(raw);
            if (json is null)
            {
                continue;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("contentData", out JsonElement contentData)
                    || contentData.ValueKind != JsonValueKind.Array)
                {
                    return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                        "Block payload format unsupported",
                        $"Property '{property.Alias}' is not recognisable Block Grid/List JSON (missing contentData).",
                        "Do not invent serialization; leave unassessed or re-save blocks in the editor.",
                        property.Alias);
                }

                foreach (JsonElement block in contentData.EnumerateArray())
                {
                    inspected++;
                    if (inspected > context.MaxBlockNodes)
                    {
                        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                            "Block inspection truncated",
                            "Block node limit reached for this request.",
                            "Narrow content or raise assessment limits in a future release.",
                            property.Alias,
                            evidence: $"limit={context.MaxBlockNodes}");
                    }

                    if (block.TryGetProperty("contentTypeKey", out _) == false
                        && block.TryGetProperty("contentTypeAlias", out _) == false)
                    {
                        issues.Add($"{property.Alias}: block missing content type identity");
                    }
                }
            }
            catch (JsonException)
            {
                return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Unknown,
                    "Block payload not parseable",
                    $"Could not parse JSON for '{property.Alias}'.",
                    "Inspect the block editor value; malformed JSON is left unchanged.",
                    property.Alias);
            }
        }

        if (issues.Count > 0)
        {
            return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Fail,
                "Block structure issues detected",
                "Mandatory empty blocks or missing block identities were found.",
                "Open the page in the block editor and complete required components.",
                evidence: string.Join("; ", issues.Take(8)));
        }

        return RuleHelpers.Result(this, ContentHealthEvaluationStatus.Pass,
            "Assessable block structures look consistent",
            $"Inspected up to {inspected} block content nodes without structural failures.",
            "No action required.");
    }
}

public sealed class ContentHealthRuleCatalog
{
    public IReadOnlyList<IContentHealthRule> All { get; } =
    [
        new MandatoryPropertyFilledRule(),
        new ExpectedMainContentRule(),
        new ThinContentAdvisoryRule(),
        new SeoTitlePresentRule(),
        new SeoDescriptionPresentRule(),
        new SeoTitleLengthRule(),
        new SeoDescriptionLengthRule(),
        new DuplicateSeoTitleRule(),
        new CanonicalUrlRule(),
        new MediaAltTextRule(),
        new LinkLabelRule(),
        new BlockGridRequiredContentRule(),
    ];
}
