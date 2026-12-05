namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Culture overrides store partial documents; missing fields inherit from the profile baseline.</summary>
public static class BusinessProfileDocumentMerge
{
    public static BusinessDocument MergeBusiness(BusinessDocument baseline, BusinessDocument? overlay)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        if (overlay is null)
            return CloneBusiness(baseline);

        BusinessDocument result = CloneBusiness(baseline);
        BusinessCompanySection c = result.Company;
        BusinessCompanySection o = overlay.Company;
        c.CompanyName = FirstNonEmpty(o.CompanyName, c.CompanyName);
        c.LegalName = FirstNonEmpty(o.LegalName, c.LegalName);
        c.Industry = FirstNonEmpty(o.Industry, c.Industry);
        c.Description = FirstNonEmpty(o.Description, c.Description);
        c.Mission = FirstNonEmpty(o.Mission, c.Mission);
        c.Vision = FirstNonEmpty(o.Vision, c.Vision);
        if (o.Categories.Count > 0)
            c.Categories = [.. o.Categories];
        c.Contact.Email = FirstNonEmpty(o.Contact.Email, c.Contact.Email);
        c.Contact.Phone = FirstNonEmpty(o.Contact.Phone, c.Contact.Phone);
        c.Contact.WebsiteUrl = FirstNonEmpty(o.Contact.WebsiteUrl, c.Contact.WebsiteUrl);
        c.Contact.Address = FirstNonEmpty(o.Contact.Address, c.Contact.Address);

        if (overlay.Offerings.Products.Count > 0)
            result.Offerings.Products = [.. overlay.Offerings.Products];
        if (overlay.Offerings.Services.Count > 0)
            result.Offerings.Services = [.. overlay.Offerings.Services];
        if (overlay.Offerings.Expertise.Count > 0)
            result.Offerings.Expertise = [.. overlay.Offerings.Expertise];

        if (overlay.Audiences.TargetAudiences.Count > 0)
            result.Audiences.TargetAudiences = [.. overlay.Audiences.TargetAudiences];
        if (overlay.Audiences.IndustriesServed.Count > 0)
            result.Audiences.IndustriesServed = [.. overlay.Audiences.IndustriesServed];

        if (overlay.Markets.Countries.Count > 0)
            result.Markets.Countries = [.. overlay.Markets.Countries];
        if (overlay.Markets.Regions.Count > 0)
            result.Markets.Regions = [.. overlay.Markets.Regions];

        if (overlay.Positioning.Differentiators.Count > 0)
            result.Positioning.Differentiators = [.. overlay.Positioning.Differentiators];
        if (overlay.Positioning.BusinessObjectives.Count > 0)
            result.Positioning.BusinessObjectives = [.. overlay.Positioning.BusinessObjectives];
        if (overlay.Positioning.MarketingObjectives.Count > 0)
            result.Positioning.MarketingObjectives = [.. overlay.Positioning.MarketingObjectives];

        if (overlay.Claims.VerifiedFacts.Count > 0)
            result.Claims.VerifiedFacts = [.. overlay.Claims.VerifiedFacts];
        if (overlay.Claims.ApprovedClaims.Count > 0)
            result.Claims.ApprovedClaims = [.. overlay.Claims.ApprovedClaims];
        if (overlay.Claims.ProhibitedClaims.Count > 0)
            result.Claims.ProhibitedClaims = [.. overlay.Claims.ProhibitedClaims];

        return result;
    }

    public static BrandDocument MergeBrand(BrandDocument baseline, BrandDocument? overlay)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        if (overlay is null)
            return CloneBrand(baseline);

        BrandDocument result = CloneBrand(baseline);
        result.Identity.BrandName = FirstNonEmpty(overlay.Identity.BrandName, result.Identity.BrandName);
        result.Identity.Tagline = FirstNonEmpty(overlay.Identity.Tagline, result.Identity.Tagline);
        if (overlay.Identity.LogoMediaKeys.Count > 0)
            result.Identity.LogoMediaKeys = [.. overlay.Identity.LogoMediaKeys];

        if (overlay.Visual.PrimaryColors.Count > 0)
            result.Visual.PrimaryColors = [.. overlay.Visual.PrimaryColors];
        if (overlay.Visual.SecondaryColors.Count > 0)
            result.Visual.SecondaryColors = [.. overlay.Visual.SecondaryColors];
        result.Visual.TypographyGuidelines = FirstNonEmpty(
            overlay.Visual.TypographyGuidelines,
            result.Visual.TypographyGuidelines);

        if (overlay.Voice.Personality.Count > 0)
            result.Voice.Personality = [.. overlay.Voice.Personality];
        result.Voice.ToneOfVoice = FirstNonEmpty(overlay.Voice.ToneOfVoice, result.Voice.ToneOfVoice);
        result.Voice.WritingStyle = FirstNonEmpty(overlay.Voice.WritingStyle, result.Voice.WritingStyle);
        if (overlay.Voice.PreferredTerminology.Count > 0)
            result.Voice.PreferredTerminology = [.. overlay.Voice.PreferredTerminology];
        if (overlay.Voice.RestrictedTerminology.Count > 0)
            result.Voice.RestrictedTerminology = [.. overlay.Voice.RestrictedTerminology];

        result.Guidelines.ContentLengthPreferences = FirstNonEmpty(
            overlay.Guidelines.ContentLengthPreferences,
            result.Guidelines.ContentLengthPreferences);
        if (overlay.Guidelines.CallsToAction.Count > 0)
            result.Guidelines.CallsToAction = [.. overlay.Guidelines.CallsToAction];
        if (overlay.Guidelines.AudienceWritingGuidelines.Count > 0)
            result.Guidelines.AudienceWritingGuidelines = [.. overlay.Guidelines.AudienceWritingGuidelines];
        result.Guidelines.SeoGuidelines = FirstNonEmpty(
            overlay.Guidelines.SeoGuidelines,
            result.Guidelines.SeoGuidelines);
        if (overlay.Guidelines.ExampleApprovedContent.Count > 0)
            result.Guidelines.ExampleApprovedContent = [.. overlay.Guidelines.ExampleApprovedContent];

        return result;
    }

    private static string? FirstNonEmpty(string? preferred, string? fallback) =>
        string.IsNullOrWhiteSpace(preferred) ? fallback : preferred.Trim();

    private static BusinessDocument CloneBusiness(BusinessDocument source) =>
        BusinessProfileDocumentSerializer.DeserializeBusiness(
            BusinessProfileDocumentSerializer.SerializeBusiness(source));

    private static BrandDocument CloneBrand(BrandDocument source) =>
        BusinessProfileDocumentSerializer.DeserializeBrand(
            BusinessProfileDocumentSerializer.SerializeBrand(source));
}
