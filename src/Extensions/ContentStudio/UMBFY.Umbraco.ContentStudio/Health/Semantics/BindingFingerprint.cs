using System.Security.Cryptography;
using System.Text;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Semantics;

/// <summary>
/// Narrow hash over exactly what an explicit mapping depends on (not the whole schema fingerprint).
/// </summary>
public static class BindingFingerprint
{
    public static string ForNone(ContentTypeProfile type, string role) =>
        Hash($"none|{type.Key:N}|{type.Alias}|{role}");

    public static string ForProperty(ContentTypeProfile type, PropertyCapability property, string role)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(property);
        string stamp = property.DataTypeUpdatedUtc?.UtcTicks.ToString() ?? "0";
        return Hash(string.Join('|',
            type.Key.ToString("N"),
            type.Alias,
            role,
            property.Key.ToString("N"),
            property.Alias,
            property.PropertyEditorAlias,
            property.DataTypeKey.ToString("N"),
            stamp,
            property.Kind));
    }

    public static string EvaluateStatus(
        string storedFingerprint,
        string liveFingerprint,
        bool propertyStillResolves,
        bool kindStillSupported)
    {
        if (!propertyStillResolves || !kindStillSupported)
            return SemanticMappingStatus.Broken;

        if (!string.Equals(storedFingerprint, liveFingerprint, StringComparison.Ordinal))
            return SemanticMappingStatus.NeedsReview;

        return SemanticMappingStatus.Valid;
    }

    /// <summary>
    /// Mapping-set fence independent of the document-type schema fingerprint.
    /// <paramref name="mappingRevision"/> is the effective-mapping fingerprint packed as a positive Int32
    /// (see <c>EffectiveMappingFingerprint.ComputeRevision</c>), not a raw Max(row.Revision).
    /// Changes when the effective mapping set (or content type) changes even if schema fingerprint is unchanged.
    /// </summary>
    public static string ForMappingFence(Guid contentTypeKey, int mappingRevision) =>
        Hash($"mapping-fence|{contentTypeKey:N}|{mappingRevision}");

    private static string Hash(string input)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }
}
