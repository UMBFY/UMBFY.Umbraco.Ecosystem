using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>Authenticated, expiring confirmation of a server-prepared planning request.</summary>
internal static class PagePlanConfirmation
{
    internal const string Purpose = "UMBFY.ContentStudio.PagePlanning.Confirmation.v1";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    internal static string Binding(
        Guid principal, PagePlanSubmitRequest request, int estimate, string catalogueFingerprint,
        AiRoute route, ContextIntelligenceJobContext? business) =>
        Fingerprint(JsonSerializer.SerializeToElement(new
        {
            principal,
            request.SiteRootKey,
            culture = request.Culture?.Trim().ToUpperInvariant() ?? string.Empty,
            request.IntentKind,
            request.ParentDocumentKey,
            request.ExistingDocumentKey,
            request.ReferenceDocumentKey,
            request.TargetDocumentTypeKey,
            request.TargetPropertyTypeKey,
            pageName = request.PageName?.Trim() ?? string.Empty,
            brief = request.Brief?.Trim() ?? string.Empty,
            objective = request.PageObjective?.Trim() ?? string.Empty,
            audience = request.TargetAudience?.Trim() ?? string.Empty,
            preferred = (request.PreferredComponentKeys ?? []).Where(k => k != Guid.Empty).OrderBy(k => k).ToArray(),
            request.ProviderConnectionId,
            route.Connection.ProviderId,
            route.Connection.ModelId,
            route.Connection.ProviderIdentityFingerprint,
            route.Connection.Revision,
            outboundConnectionFingerprint = PagePlanConnectionFence.Capture(route.Connection),
            continuesWith = route.NextFingerprint,
            request.SchemaFingerprint,
            catalogueFingerprint,
            estimate,
            request.IncludeBusinessContext,
            businessFingerprint = business is null ? string.Empty : Fingerprint(JsonSerializer.SerializeToElement(business)),
        }));

    internal static string Issue(IDataProtector protector, string binding, DateTime issued, DateTime expires)
    {
        try
        {
            return protector.Protect(JsonSerializer.Serialize(new Payload(1, binding, issued.Ticks, expires.Ticks)));
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidOperationException)
        {
            throw new PagePlanningValidationException("Confirmation protection is unavailable. Check the Data Protection key ring.");
        }
    }

    internal static bool TryValidate(IDataProtector protector, string? token, string binding, DateTime now, out string? failure)
    {
        failure = "A valid confirmation bound to the current page-plan estimate is required.";
        if (string.IsNullOrWhiteSpace(token) || token.Length > 4096)
            return false;

        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(protector.Unprotect(token));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException or InvalidOperationException)
        {
            return false;
        }

        if (payload is null || payload.Version != 1
            || payload.IssuedTicks < DateTime.MinValue.Ticks || payload.ExpiresTicks > DateTime.MaxValue.Ticks
            || payload.ExpiresTicks < payload.IssuedTicks
            || payload.ExpiresTicks - payload.IssuedTicks > Lifetime.Ticks
            || payload.IssuedTicks > now.Ticks + TimeSpan.TicksPerMinute)
            return false;
        if (now.Ticks >= payload.ExpiresTicks)
        {
            failure = "Confirmation has expired. Request a fresh estimate and confirm again.";
            return false;
        }
        if (!string.Equals(payload.Binding, binding, StringComparison.Ordinal))
        {
            failure = "Confirmation does not match the authorized page-plan request. Confirm the current estimate.";
            return false;
        }

        failure = null;
        return true;
    }

    private static string Fingerprint(JsonElement element)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteCanonical(writer, element);
        return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
    }

    // Canonicalize object members (including dictionary keys); preserve array ordering.
    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (JsonProperty member in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(member.Name);
                    WriteCanonical(writer, member.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement item in element.EnumerateArray())
                    WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }

    private sealed record Payload(int Version, string Binding, long IssuedTicks, long ExpiresTicks);
}
