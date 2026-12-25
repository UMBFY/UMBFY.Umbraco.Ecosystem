using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryFieldPathApplier
{
    public static bool TryGetCurrentValue(
        BusinessDocument business,
        BrandDocument brand,
        string fieldPath,
        out string? value)
    {
        value = null;
        if (!BusinessDiscoveryFieldCatalog.TryGet(fieldPath, out BusinessDiscoveryFieldDefinition? def))
            return false;

        object? current = def.DocumentKind switch
        {
            BusinessDiscoveryDocumentKinds.Business => NavigateBusiness(business, fieldPath),
            BusinessDiscoveryDocumentKinds.Brand => NavigateBrand(brand, fieldPath),
            _ => null,
        };

        value = SerializeValue(current);
        return true;
    }

    public static bool TryApply(
        BusinessDocument business,
        BrandDocument brand,
        string fieldPath,
        string operationType,
        string proposedValue,
        out string? failure)
    {
        failure = null;
        if (!BusinessDiscoveryFieldCatalog.TryGet(fieldPath, out BusinessDiscoveryFieldDefinition? def))
        {
            failure = "Unknown field path.";
            return false;
        }

        if (def.DocumentKind == BusinessDiscoveryDocumentKinds.Business)
        {
            if (!ApplyBusiness(business, fieldPath, operationType, proposedValue))
            {
                failure = "Could not apply business field.";
                return false;
            }

            return true;
        }

        if (!ApplyBrand(brand, fieldPath, operationType, proposedValue))
        {
            failure = "Could not apply brand field.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns true when the persisted document already reflects the proposed mutation for
    /// <paramref name="operationType"/>. Collection appends check membership of proposed entries;
    /// clear-missing requires an empty value; set requires exact value equality.
    /// </summary>
    public static bool TryVerifyMutationApplied(
        BusinessDocument business,
        BrandDocument brand,
        string fieldPath,
        string operationType,
        string? expectedValue)
    {
        if (!BusinessDiscoveryFieldCatalog.TryGet(fieldPath, out BusinessDiscoveryFieldDefinition? def))
            return false;

        object? current = def.DocumentKind switch
        {
            BusinessDiscoveryDocumentKinds.Business => NavigateBusiness(business, fieldPath),
            BusinessDiscoveryDocumentKinds.Brand => NavigateBrand(brand, fieldPath),
            _ => null,
        };

        if (string.Equals(operationType, BusinessDiscoveryOperationTypes.ClearMissing, StringComparison.Ordinal))
            return IsCleared(current);

        if (string.Equals(operationType, BusinessDiscoveryOperationTypes.Append, StringComparison.Ordinal))
            return CollectionContainsExpected(current, expectedValue);

        string? serialized = SerializeValue(current);
        return string.Equals(Normalize(expectedValue), Normalize(serialized), StringComparison.Ordinal);
    }

    /// <summary>
    /// The part of a suggested value the profile does not have yet: the new lines of a list, or the whole text of a
    /// single value. Empty when the profile already says all of it, so nobody is asked to accept what is there.
    /// </summary>
    public static string WhatIsNew(
        BusinessDocument business,
        BrandDocument brand,
        string fieldPath,
        string operationType,
        string proposedValue)
    {
        if (string.Equals(operationType, BusinessDiscoveryOperationTypes.ClearMissing, StringComparison.Ordinal))
            return proposedValue;

        bool isList = BusinessDiscoveryFieldCatalog.TryGet(fieldPath, out BusinessDiscoveryFieldDefinition? field) && field.AllowsAppend;
        if (!isList)
            return TryVerifyMutationApplied(business, brand, fieldPath, operationType, proposedValue) ? string.Empty : proposedValue;

        return string.Join('\n', proposedValue
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !TryVerifyMutationApplied(business, brand, fieldPath, BusinessDiscoveryOperationTypes.Append, line)));
    }

    private static bool IsCleared(object? current) =>
        current switch
        {
            null => true,
            string s => string.IsNullOrWhiteSpace(s),
            System.Collections.ICollection collection => collection.Count == 0,
            _ => false,
        };

    private static bool CollectionContainsExpected(object? current, string? expectedValue)
    {
        if (string.IsNullOrWhiteSpace(expectedValue))
            return true;

        string[] parts = expectedValue.Split(
            '\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return current switch
        {
            List<string> strings => parts.All(part => strings.Contains(part, StringComparer.Ordinal)),
            List<NamedBusinessItem> named => parts.All(part =>
            {
                NamedBusinessItem? item = TryParseNamedItem(part);
                return item is not null
                    && named.Any(n => string.Equals(n.Name, item.Name, StringComparison.Ordinal));
            }),
            List<BusinessClaimItem> claims => parts.All(part =>
            {
                string text = part;
                try
                {
                    BusinessClaimItem? parsed = JsonSerializer.Deserialize<BusinessClaimItem>(part);
                    if (!string.IsNullOrWhiteSpace(parsed?.Text))
                        text = parsed.Text!;
                }
                catch (JsonException)
                {
                    // plain line
                }

                return claims.Any(c => string.Equals(c.Text, text, StringComparison.Ordinal));
            }),
            string scalar => parts.All(part =>
                scalar.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Contains(part, StringComparer.Ordinal)
                || scalar.Contains(part, StringComparison.Ordinal)),
            _ => false,
        };
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static object? NavigateBusiness(BusinessDocument doc, string fieldPath) =>
        fieldPath switch
        {
            "business.company.companyName" => doc.Company.CompanyName,
            "business.company.legalName" => doc.Company.LegalName,
            "business.company.industry" => doc.Company.Industry,
            "business.company.categories" => doc.Company.Categories,
            "business.company.description" => doc.Company.Description,
            "business.company.mission" => doc.Company.Mission,
            "business.company.vision" => doc.Company.Vision,
            "business.offerings.products" => doc.Offerings.Products,
            "business.offerings.services" => doc.Offerings.Services,
            "business.offerings.expertise" => doc.Offerings.Expertise,
            "business.audiences.targetAudiences" => doc.Audiences.TargetAudiences,
            "business.audiences.industriesServed" => doc.Audiences.IndustriesServed,
            "business.claims.verifiedFacts" => doc.Claims.VerifiedFacts,
            "business.claims.approvedClaims" => doc.Claims.ApprovedClaims,
            "business.claims.prohibitedClaims" => doc.Claims.ProhibitedClaims,
            "business.markets.countries" => doc.Markets.Countries,
            "business.markets.regions" => doc.Markets.Regions,
            "business.positioning.differentiators" => doc.Positioning.Differentiators,
            "business.positioning.businessObjectives" => doc.Positioning.BusinessObjectives,
            "business.positioning.marketingObjectives" => doc.Positioning.MarketingObjectives,
            "business.company.contact.email" => doc.Company.Contact.Email,
            "business.company.contact.phone" => doc.Company.Contact.Phone,
            "business.company.contact.websiteUrl" => doc.Company.Contact.WebsiteUrl,
            "business.company.contact.address" => doc.Company.Contact.Address,
            _ => null,
        };

    private static object? NavigateBrand(BrandDocument doc, string fieldPath) =>
        fieldPath switch
        {
            "brand.identity.brandName" => doc.Identity.BrandName,
            "brand.identity.tagline" => doc.Identity.Tagline,
            "brand.voice.personality" => doc.Voice.Personality,
            "brand.voice.toneOfVoice" => doc.Voice.ToneOfVoice,
            "brand.voice.writingStyle" => doc.Voice.WritingStyle,
            "brand.voice.preferredTerminology" => doc.Voice.PreferredTerminology,
            "brand.voice.restrictedTerminology" => doc.Voice.RestrictedTerminology,
            "brand.guidelines.seoGuidelines" => doc.Guidelines.SeoGuidelines,
            "brand.guidelines.contentLengthPreferences" => doc.Guidelines.ContentLengthPreferences,
            "brand.guidelines.callsToAction" => doc.Guidelines.CallsToAction,
            "brand.guidelines.exampleApprovedContent" => doc.Guidelines.ExampleApprovedContent,
            _ => null,
        };

    private static bool ApplyBusiness(
        BusinessDocument doc,
        string fieldPath,
        string operationType,
        string proposedValue)
    {
        if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
            proposedValue = string.Empty;

        switch (fieldPath)
        {
            case "business.company.companyName":
                doc.Company.CompanyName = SetScalar(doc.Company.CompanyName, operationType, proposedValue);
                return true;
            case "business.company.legalName":
                doc.Company.LegalName = SetScalar(doc.Company.LegalName, operationType, proposedValue);
                return true;
            case "business.company.industry":
                doc.Company.Industry = SetScalar(doc.Company.Industry, operationType, proposedValue);
                return true;
            case "business.company.categories":
                return AppendList(doc.Company.Categories, operationType, proposedValue);
            case "business.company.description":
                doc.Company.Description = SetScalar(doc.Company.Description, operationType, proposedValue);
                return true;
            case "business.company.mission":
                doc.Company.Mission = SetScalar(doc.Company.Mission, operationType, proposedValue);
                return true;
            case "business.company.vision":
                doc.Company.Vision = SetScalar(doc.Company.Vision, operationType, proposedValue);
                return true;
            case "business.offerings.products":
                return AppendNamedItems(doc.Offerings.Products, operationType, proposedValue);
            case "business.offerings.services":
                return AppendNamedItems(doc.Offerings.Services, operationType, proposedValue);
            case "business.offerings.expertise":
                return AppendList(doc.Offerings.Expertise, operationType, proposedValue);
            case "business.audiences.targetAudiences":
                return AppendNamedItems(doc.Audiences.TargetAudiences, operationType, proposedValue);
            case "business.audiences.industriesServed":
                return AppendList(doc.Audiences.IndustriesServed, operationType, proposedValue);
            case "business.claims.verifiedFacts":
                return AppendClaimItems(doc.Claims.VerifiedFacts, operationType, proposedValue);
            case "business.claims.approvedClaims":
                return AppendClaimItems(doc.Claims.ApprovedClaims, operationType, proposedValue);
            case "business.claims.prohibitedClaims":
                return AppendClaimItems(doc.Claims.ProhibitedClaims, operationType, proposedValue);
            case "business.markets.countries":
                return AppendList(doc.Markets.Countries, operationType, proposedValue);
            case "business.markets.regions":
                return AppendList(doc.Markets.Regions, operationType, proposedValue);
            case "business.positioning.differentiators":
                return AppendList(doc.Positioning.Differentiators, operationType, proposedValue);
            case "business.positioning.businessObjectives":
                return AppendList(doc.Positioning.BusinessObjectives, operationType, proposedValue);
            case "business.positioning.marketingObjectives":
                return AppendList(doc.Positioning.MarketingObjectives, operationType, proposedValue);
            case "business.company.contact.email":
                doc.Company.Contact.Email = SetScalar(doc.Company.Contact.Email, operationType, proposedValue);
                return true;
            case "business.company.contact.phone":
                doc.Company.Contact.Phone = SetScalar(doc.Company.Contact.Phone, operationType, proposedValue);
                return true;
            case "business.company.contact.websiteUrl":
                doc.Company.Contact.WebsiteUrl = SetScalar(doc.Company.Contact.WebsiteUrl, operationType, proposedValue);
                return true;
            case "business.company.contact.address":
                doc.Company.Contact.Address = SetScalar(doc.Company.Contact.Address, operationType, proposedValue);
                return true;
            default:
                return false;
        }
    }

    private static bool ApplyBrand(BrandDocument doc, string fieldPath, string operationType, string proposedValue)
    {
        if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
            proposedValue = string.Empty;

        switch (fieldPath)
        {
            case "brand.identity.brandName":
                doc.Identity.BrandName = SetScalar(doc.Identity.BrandName, operationType, proposedValue);
                return true;
            case "brand.identity.tagline":
                doc.Identity.Tagline = SetScalar(doc.Identity.Tagline, operationType, proposedValue);
                return true;
            case "brand.voice.personality":
                return AppendList(doc.Voice.Personality, operationType, proposedValue);
            case "brand.voice.toneOfVoice":
                doc.Voice.ToneOfVoice = SetScalar(doc.Voice.ToneOfVoice, operationType, proposedValue);
                return true;
            case "brand.voice.writingStyle":
                doc.Voice.WritingStyle = SetScalar(doc.Voice.WritingStyle, operationType, proposedValue);
                return true;
            case "brand.voice.preferredTerminology":
                return AppendList(doc.Voice.PreferredTerminology, operationType, proposedValue);
            case "brand.voice.restrictedTerminology":
                return AppendList(doc.Voice.RestrictedTerminology, operationType, proposedValue);
            case "brand.guidelines.seoGuidelines":
                doc.Guidelines.SeoGuidelines = SetScalar(doc.Guidelines.SeoGuidelines, operationType, proposedValue);
                return true;
            case "brand.guidelines.contentLengthPreferences":
                doc.Guidelines.ContentLengthPreferences =
                    SetScalar(doc.Guidelines.ContentLengthPreferences, operationType, proposedValue);
                return true;
            case "brand.guidelines.callsToAction":
                return AppendList(doc.Guidelines.CallsToAction, operationType, proposedValue);
            case "brand.guidelines.exampleApprovedContent":
                return AppendList(doc.Guidelines.ExampleApprovedContent, operationType, proposedValue);
            default:
                return false;
        }
    }

    private static string? SetScalar(string? current, string operationType, string proposedValue) =>
        operationType switch
        {
            BusinessDiscoveryOperationTypes.Set => string.IsNullOrEmpty(proposedValue) ? null : proposedValue,
            BusinessDiscoveryOperationTypes.ClearMissing => null,
            BusinessDiscoveryOperationTypes.Append =>
                string.IsNullOrEmpty(current)
                    ? (string.IsNullOrEmpty(proposedValue) ? null : proposedValue)
                    : $"{current}\n{proposedValue}",
            _ => current,
        };

    private static bool AppendNamedItems(List<NamedBusinessItem> list, string operationType, string proposedValue)
    {
        if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
        {
            list.Clear();
            return true;
        }

        if (string.IsNullOrWhiteSpace(proposedValue))
            return operationType != BusinessDiscoveryOperationTypes.Set;

        foreach (string part in proposedValue.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            NamedBusinessItem? item = TryParseNamedItem(part);
            if (item is null || string.IsNullOrWhiteSpace(item.Name))
                continue;
            if (!list.Any(i => string.Equals(i.Name, item.Name, StringComparison.Ordinal)))
                list.Add(item);
        }

        return true;
    }

    private static bool AppendClaimItems(List<BusinessClaimItem> list, string operationType, string proposedValue)
    {
        if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
        {
            list.Clear();
            return true;
        }

        if (string.IsNullOrWhiteSpace(proposedValue))
            return operationType != BusinessDiscoveryOperationTypes.Set;

        foreach (string part in proposedValue.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string text = part;
            try
            {
                BusinessClaimItem? parsed = JsonSerializer.Deserialize<BusinessClaimItem>(part);
                if (!string.IsNullOrWhiteSpace(parsed?.Text))
                    text = parsed.Text!;
            }
            catch (JsonException)
            {
                // plain line
            }

            if (list.Any(i => string.Equals(i.Text, text, StringComparison.Ordinal)))
                continue;
            list.Add(new BusinessClaimItem { Text = text });
        }

        return true;
    }

    private static NamedBusinessItem? TryParseNamedItem(string part)
    {
        try
        {
            return JsonSerializer.Deserialize<NamedBusinessItem>(part);
        }
        catch (JsonException)
        {
            return new NamedBusinessItem { Name = part };
        }
    }

    private static bool AppendList(List<string> list, string operationType, string proposedValue)
    {
        if (operationType == BusinessDiscoveryOperationTypes.ClearMissing)
        {
            list.Clear();
            return true;
        }

        if (string.IsNullOrWhiteSpace(proposedValue))
            return operationType != BusinessDiscoveryOperationTypes.Set;

        foreach (string part in proposedValue.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!list.Contains(part, StringComparer.Ordinal))
                list.Add(part);
        }

        return true;
    }

    private static string? SerializeValue(object? value) =>
        value switch
        {
            null => null,
            string s => s,
            _ => JsonSerializer.Serialize(value),
        };
}