using System.Globalization;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Links;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Bounds and safety rules for SK-07 marketing items.</summary>
public static class MarketingValidation
{
    public const int FeatureMin = 1;
    public const int FeatureMax = 12;
    public const int CardMin = 1;
    public const int CardMax = 24;
    public const int FaqMin = 1;
    public const int FaqMax = 40;
    public const int TestimonialMax = 24;
    public const int StatisticMax = 12;
    public const int LogoMax = 32;
    public const int PricingPlanMax = 6;
    public const int GalleryMax = 48;
    public const int TabMax = 12;
    public const int RelatedMax = 12;

    private static readonly Regex SafeIconKey = new(@"^[a-z0-9][a-z0-9._-]{0,63}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> IsoCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "USD", "EUR", "GBP", "SEK", "NOK", "DKK", "CHF", "CAD", "AUD", "JPY", "PLN", "CZK", "INR", "NZD", "SGD", "AED", "HKD", "ZAR", "BRL", "MXN",
    };

    public static IReadOnlyList<T> CapOrdered<T>(IEnumerable<T> items, int max, out bool truncated)
    {
        List<T> list = items.Take(max + 1).ToList();
        truncated = list.Count > max;
        if (truncated)
        {
            list = list.Take(max).ToList();
        }

        return list;
    }

    public static bool IsSafeIconKey(string? iconKey) =>
        string.IsNullOrWhiteSpace(iconKey) || SafeIconKey.IsMatch(iconKey.Trim());

    public static bool IsIsoCurrency(string? code) =>
        !string.IsNullOrWhiteSpace(code) && IsoCurrencies.Contains(code.Trim());

    public static string FormatStatistic(StatisticItem item, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        if (!string.IsNullOrWhiteSpace(item.DisplayText))
        {
            return item.DisplayText!;
        }

        return $"{item.Prefix}{FormatStatisticNumber(item.Value, culture)}{item.Suffix}";
    }

    /// <summary>
    /// The figure in the page language's number format (0.88): digit grouping ("1,500", "1.500", "1 500") and the
    /// decimals it was written with ("98.5", "98,5").
    /// </summary>
    public static string FormatStatisticNumber(decimal value, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        return value.ToString("N" + StatisticsLayout.Decimals(value).ToString(CultureInfo.InvariantCulture), culture);
    }

    /// <summary>
    /// The plan's price as visitors read it: Price Text when set, else the amount with its currency symbol in the
    /// page language's number format ("€29", "29,00 €", "CHF 49"). Whole amounts show no decimals.
    /// </summary>
    public static string FormatPrice(PricingPlan plan, CultureInfo? culture = null)
    {
        if (!string.IsNullOrWhiteSpace(plan.DisplayPriceText))
        {
            return plan.DisplayPriceText!;
        }

        return plan.Price is { } price ? FormatAmount(price, plan.CurrencyCode, culture) : string.Empty;
    }

    /// <summary>An amount in a currency (ISO code; unknown → USD), in <paramref name="culture"/> (default: the current one).</summary>
    public static string FormatAmount(decimal amount, string? currencyCode, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        string currency = IsIsoCurrency(currencyCode) ? currencyCode!.Trim().ToUpperInvariant() : "USD";
        string symbol = CurrencySymbols.TryGetValue(currency, out string? known) ? known : currency;
        NumberFormatInfo format = (NumberFormatInfo)culture.NumberFormat.Clone();
        format.CurrencySymbol = symbol;
        format.CurrencyDecimalDigits = amount == decimal.Truncate(amount) ? 0 : 2;
        if (symbol.All(char.IsLetter) && symbol.Length > 1)
        {
            // A word-like symbol ("CHF", "kr") needs a space where the language glues a sign to the number ("$5").
            format.CurrencyPositivePattern = format.CurrencyPositivePattern switch { 0 => 2, 1 => 3, _ => format.CurrencyPositivePattern };
        }

        return amount.ToString("C", format);
    }

    /// <summary>Symbols visitors recognise. Dollar currencies other than USD say which; the rest use the ISO code.</summary>
    private static readonly Dictionary<string, string> CurrencySymbols = new(StringComparer.Ordinal)
    {
        ["USD"] = "$", ["EUR"] = "€", ["GBP"] = "£", ["JPY"] = "¥", ["CNY"] = "¥", ["INR"] = "₹", ["KRW"] = "₩",
        ["AUD"] = "A$", ["CAD"] = "CA$", ["NZD"] = "NZ$", ["HKD"] = "HK$", ["SGD"] = "S$", ["MXN"] = "MX$", ["BRL"] = "R$",
        ["CHF"] = "CHF", ["SEK"] = "kr", ["NOK"] = "kr", ["DKK"] = "kr", ["ISK"] = "kr", ["PLN"] = "zł", ["CZK"] = "Kč",
        ["HUF"] = "Ft", ["ZAR"] = "R", ["TRY"] = "₺", ["ILS"] = "₪", ["UAH"] = "₴", ["PHP"] = "₱", ["THB"] = "฿",
        ["VND"] = "₫", ["NGN"] = "₦",
    };
}

/// <summary>Allow-listed video embed URL builder. Rejects arbitrary iframe HTML.</summary>
public static class VideoEmbedValidator
{
    public static (bool Ok, ApprovedVideoProvider Provider, string? EmbedUrl, string? ThumbnailUrl, string? Diagnostic) TryResolve(string? inputUrl)
    {
        if (string.IsNullOrWhiteSpace(inputUrl))
        {
            return (false, ApprovedVideoProvider.None, null, null, "video-empty");
        }

        if (!Uri.TryCreate(inputUrl.Trim(), UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return (false, ApprovedVideoProvider.None, null, null, "video-invalid-uri");
        }

        string host = uri.Host.ToLowerInvariant();
        if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "youtu.be")
        {
            string[] segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            string? id = host == "youtu.be"
                ? segments.FirstOrDefault()
                : segments is ["embed" or "shorts" or "live", { } pathId, ..] ? pathId : ExtractQueryValue(uri.Query, "v");

            if (string.IsNullOrWhiteSpace(id) || id.Length > 32 || id.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
            {
                return (false, ApprovedVideoProvider.None, null, null, "video-youtube-id");
            }

            // Privacy-conscious youtube-nocookie host; lazy loading left to renderer. A start time from the share link
            // (?t=76, &t=1m16s, ?start=76 or #t=76) carries over: the player otherwise opens at 0:00.
            string embed = $"https://www.youtube-nocookie.com/embed/{id}?rel=0";
            if (StartSeconds(ExtractQueryValue(uri.Query, "start") ?? ExtractQueryValue(uri.Query, "t") ?? ExtractQueryValue(uri.Fragment, "t")) is { } start)
            {
                embed += "&start=" + start.ToString(CultureInfo.InvariantCulture);
            }

            // Public cover image (no API). Used when editors skip the poster media picker.
            string thumb = $"https://i.ytimg.com/vi/{id}/hqdefault.jpg";
            return (true, ApprovedVideoProvider.YouTube, embed, thumb, null);
        }

        if (host is "vimeo.com" or "www.vimeo.com" or "player.vimeo.com")
        {
            string id = uri.AbsolutePath.Trim('/').Split('/').LastOrDefault() ?? string.Empty;
            if (!Regex.IsMatch(id, @"^\d{6,12}$"))
            {
                return (false, ApprovedVideoProvider.None, null, null, "video-vimeo-id");
            }

            // Vimeo has no stable public cover URL without their API — editors should pick a poster.
            string vimeo = $"https://player.vimeo.com/video/{id}";
            if (StartSeconds(ExtractQueryValue(uri.Fragment, "t")) is { } vimeoStart)
            {
                vimeo += "#t=" + vimeoStart.ToString(CultureInfo.InvariantCulture) + "s";
            }

            return (true, ApprovedVideoProvider.Vimeo, vimeo, null, null);
        }

        return (false, ApprovedVideoProvider.None, null, null, "video-provider-not-allowed");
    }

    /// <summary>
    /// A start time in seconds from "76", "76s", "1m16s" or "1h2m3s"; null for none, zero or anything else.
    /// </summary>
    public static int? StartSeconds(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        Match match = Regex.Match(value.Trim().ToLowerInvariant(), @"^(?:(\d{1,2})h)?(?:(\d{1,4})m)?(?:(\d{1,6})s?)?$");
        if (!match.Success || match.Length == 0)
        {
            return null;
        }

        static int Part(Group g) => g.Success ? int.Parse(g.Value, CultureInfo.InvariantCulture) : 0;
        int seconds = (Part(match.Groups[1]) * 3600) + (Part(match.Groups[2]) * 60) + Part(match.Groups[3]);
        return seconds is > 0 and <= 86_400 ? seconds : null;
    }

    private static string? ExtractQueryValue(string query, string key)
    {
        if (string.IsNullOrEmpty(query))
        {
            return null;
        }

        string trimmed = query.TrimStart('?', '#');
        foreach (string part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length == 2 && string.Equals(Uri.UnescapeDataString(pair[0]), key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(pair[1]);
            }
        }

        return null;
    }
}

/// <summary>Resolves and validates marketing item collections.</summary>
public interface IMarketingItemNormalizer
{
    IReadOnlyList<FeatureItem> NormalizeFeatures(IEnumerable<FeatureItem> items, int min, int max, List<string> diagnostics);
    IReadOnlyList<CardItem> NormalizeCards(IEnumerable<CardItem> items, int max, List<string> diagnostics);
    IReadOnlyList<FaqItem> NormalizeFaqs(IEnumerable<FaqItem> items, List<string> diagnostics);
    IReadOnlyList<TestimonialItem> NormalizeTestimonials(IEnumerable<TestimonialItem> items, List<string> diagnostics);
    IReadOnlyList<StatisticItem> NormalizeStatistics(IEnumerable<StatisticItem> items, List<string> diagnostics);
    IReadOnlyList<LogoItem> NormalizeLogos(IEnumerable<LogoItem> items, List<string> diagnostics);
    IReadOnlyList<PricingPlan> NormalizePlans(IEnumerable<PricingPlan> items, List<string> diagnostics);
    IReadOnlyList<GalleryItem> NormalizeGallery(IEnumerable<GalleryItem> items, List<string> diagnostics);
    IReadOnlyList<TabItem> NormalizeTabs(IEnumerable<TabItem> items, List<string> diagnostics);
}

public sealed class MarketingItemNormalizer : IMarketingItemNormalizer
{
    private readonly IUmbfyLinkResolver _links;

    public MarketingItemNormalizer(IUmbfyLinkResolver links) => _links = links;

    public IReadOnlyList<FeatureItem> NormalizeFeatures(IEnumerable<FeatureItem> items, int min, int max, List<string> diagnostics)
    {
        List<FeatureItem> accepted = [];
        foreach (FeatureItem item in items.OrderBy(i => i.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(item.Title))
            {
                diagnostics.Add("feature-empty-title");
                continue;
            }

            if (!MarketingValidation.IsSafeIconKey(item.IconKey))
            {
                diagnostics.Add("feature-unsafe-icon");
                continue;
            }

            if (item.Link is not null)
            {
                UmbfyLink? resolved = _links.Resolve(item.Link);
                if (resolved is null)
                {
                    diagnostics.Add("feature-link-dropped");
                    accepted.Add(item with { Link = null });
                    continue;
                }
            }

            accepted.Add(item);
            if (accepted.Count >= max)
            {
                diagnostics.Add($"feature-truncated:{max}");
                break;
            }
        }

        if (accepted.Count < min)
        {
            diagnostics.Add($"feature-below-min:{min}");
        }

        return accepted;
    }

    public IReadOnlyList<CardItem> NormalizeCards(IEnumerable<CardItem> items, int max, List<string> diagnostics)
    {
        List<CardItem> accepted = [];
        foreach (CardItem raw in items.OrderBy(i => i.SortOrder))
        {
            CardItem item = raw;
            if (string.IsNullOrWhiteSpace(item.Title))
            {
                diagnostics.Add("card-empty-title");
                continue;
            }

            if (item.Link is not null && _links.Resolve(item.Link) is null)
            {
                diagnostics.Add("card-link-dropped");
                item = item with { Link = null };
            }

            // Avoid nested anchors: drop per-card link when buttons present.
            if (item.Buttons is { Buttons.Count: > 0 } && item.Link is not null)
            {
                diagnostics.Add("card-link-suppressed-for-buttons");
                item = item with { Link = null };
            }

            accepted.Add(item);
            if (accepted.Count >= max)
            {
                diagnostics.Add($"card-truncated:{max}");
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<FaqItem> NormalizeFaqs(IEnumerable<FaqItem> items, List<string> diagnostics)
    {
        List<FaqItem> accepted = [];
        foreach (FaqItem item in items.OrderBy(i => i.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(item.Question) || string.IsNullOrWhiteSpace(item.AnswerHtml))
            {
                diagnostics.Add("faq-incomplete");
                continue;
            }

            accepted.Add(item);
            if (accepted.Count >= MarketingValidation.FaqMax)
            {
                diagnostics.Add($"faq-truncated:{MarketingValidation.FaqMax}");
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<TestimonialItem> NormalizeTestimonials(IEnumerable<TestimonialItem> items, List<string> diagnostics)
    {
        List<TestimonialItem> accepted = [];
        foreach (TestimonialItem raw in items.OrderBy(i => i.SortOrder))
        {
            TestimonialItem item = raw;
            if (string.IsNullOrWhiteSpace(item.Quote) || string.IsNullOrWhiteSpace(item.AuthorName))
            {
                diagnostics.Add("testimonial-incomplete");
                continue;
            }

            if (item.Rating is < 1 or > 5)
            {
                diagnostics.Add("testimonial-rating-clamped");
                item = item with { Rating = item.Rating is null ? null : Math.Clamp(item.Rating.Value, 1, 5) };
            }

            accepted.Add(item);
            if (accepted.Count >= MarketingValidation.TestimonialMax)
            {
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<StatisticItem> NormalizeStatistics(IEnumerable<StatisticItem> items, List<string> diagnostics)
    {
        List<StatisticItem> accepted = [];
        foreach (StatisticItem item in items.OrderBy(i => i.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(item.Label))
            {
                diagnostics.Add("stat-empty-label");
                continue;
            }

            if (item.Value is < -1_000_000_000_000m or > 1_000_000_000_000m)
            {
                diagnostics.Add("stat-value-out-of-range");
                continue;
            }

            if (!MarketingValidation.IsSafeIconKey(item.IconKey))
            {
                diagnostics.Add("stat-unsafe-icon");
                continue;
            }

            accepted.Add(item);
            if (accepted.Count >= MarketingValidation.StatisticMax)
            {
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<LogoItem> NormalizeLogos(IEnumerable<LogoItem> items, List<string> diagnostics)
    {
        List<LogoItem> accepted = [];
        foreach (LogoItem raw in items.OrderBy(i => i.SortOrder))
        {
            LogoItem item = raw;
            if (string.IsNullOrWhiteSpace(item.BrandName))
            {
                diagnostics.Add("logo-empty-name");
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.LogoUrl) && string.IsNullOrWhiteSpace(item.AltText))
            {
                // Text-only brand fallback is allowed; empty logo without name already rejected.
            }

            if (item.Link is not null && _links.Resolve(item.Link) is null)
            {
                item = item with { Link = null };
                diagnostics.Add("logo-link-dropped");
            }

            accepted.Add(item);
            if (accepted.Count >= MarketingValidation.LogoMax)
            {
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<PricingPlan> NormalizePlans(IEnumerable<PricingPlan> items, List<string> diagnostics)
    {
        List<PricingPlan> accepted = [];
        foreach (PricingPlan raw in items.OrderBy(i => i.SortOrder))
        {
            PricingPlan item = raw;
            if (string.IsNullOrWhiteSpace(item.Name))
            {
                diagnostics.Add("plan-empty-name");
                continue;
            }

            if (item.Price is null && string.IsNullOrWhiteSpace(item.DisplayPriceText))
            {
                diagnostics.Add("plan-missing-price");
                continue;
            }

            if (item.Price is not null && !MarketingValidation.IsIsoCurrency(item.CurrencyCode))
            {
                diagnostics.Add("plan-currency-fallback");
                item = item with { CurrencyCode = "USD" };
            }

            accepted.Add(item);
            if (accepted.Count >= MarketingValidation.PricingPlanMax)
            {
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<GalleryItem> NormalizeGallery(IEnumerable<GalleryItem> items, List<string> diagnostics)
    {
        List<GalleryItem> accepted = [];
        foreach (GalleryItem item in items.OrderBy(i => i.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(item.ImageUrl))
            {
                diagnostics.Add("gallery-empty-image");
                continue;
            }

            accepted.Add(item with { AltText = string.IsNullOrWhiteSpace(item.AltText) ? string.Empty : item.AltText });
            if (accepted.Count >= MarketingValidation.GalleryMax)
            {
                break;
            }
        }

        return accepted;
    }

    public IReadOnlyList<TabItem> NormalizeTabs(IEnumerable<TabItem> items, List<string> diagnostics)
    {
        List<TabItem> accepted = [];
        int index = 0;
        foreach (TabItem item in items.OrderBy(i => i.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(item.Label) || string.IsNullOrWhiteSpace(item.ContentHtml))
            {
                diagnostics.Add("tab-incomplete");
                continue;
            }

            string panelId = string.IsNullOrWhiteSpace(item.PanelId) ? $"umbfy-tab-panel-{index}" : item.PanelId!;
            accepted.Add(item with { PanelId = panelId });
            index++;
            if (accepted.Count >= MarketingValidation.TabMax)
            {
                break;
            }
        }

        return accepted;
    }
}
