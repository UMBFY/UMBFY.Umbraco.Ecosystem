using System.Security.Cryptography;
using System.Text;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public static class DependencyEdgeIdentity
{
    public static string Compute(
        Guid sourceKey,
        string propertyAlias,
        string? culture,
        string? segment,
        string path,
        Guid targetKey,
        DependencyTargetKind targetKind,
        DependencyType dependencyType)
    {
        var payload = string.Join('\u001f',
            sourceKey.ToString("D"),
            propertyAlias,
            culture ?? string.Empty,
            segment ?? string.Empty,
            path,
            targetKey.ToString("D"),
            ((int)targetKind).ToString(),
            ((int)dependencyType).ToString());

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash);
    }
}
