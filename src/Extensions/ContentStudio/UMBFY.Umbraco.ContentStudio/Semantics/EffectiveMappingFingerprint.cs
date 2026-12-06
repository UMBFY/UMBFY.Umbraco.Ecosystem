using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

/// <summary>
/// Deterministic effective-mapping fence used as <c>MappingRevision</c> on plans, jobs and proposals.
/// Max(revision) alone cannot detect independent edits to a lower-revision mapping row; this fingerprint
/// covers identities, roles, property bindings, scope, culture, per-row revision and write eligibility.
/// Stored as a positive Int32 so existing job/proposal columns and
/// <see cref="Health.Semantics.BindingFingerprint.ForMappingFence"/> remain compatible without a schema migration.
/// </summary>
/// <remarks>
/// <para>
/// Pre-0.3.25 rows may still store a legacy Max(row.Revision) integer. Those values are never reinterpreted as
/// validated fingerprints. Drift checks compare the stored Int32 to the live
/// <see cref="ComputeRevision"/> result; a Max(revision) stamp almost always mismatches and fails closed with an
/// actionable refresh/regenerate message (plan refresh, proposal regenerate, or apply refusal).
/// </para>
/// <para>
/// Do not migrate stored Max(revision) values in place — regenerate the job/proposal after upgrading so the
/// fingerprint is computed from the current effective mapping set.
/// </para>
/// </remarks>
public static class EffectiveMappingFingerprint
{
    /// <summary>
    /// Returns 0 when there are no effective mappings; otherwise a stable positive Int32 derived from the set.
    /// Zero is never treated as a validated fingerprint when a non-empty plan/proposal mapping set exists —
    /// executors and apply gates fail closed rather than skipping drift detection.
    /// </summary>
    public static int ComputeRevision(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<SemanticMappingView> mappings)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        if (mappings.Count == 0)
            return 0;

        string payload = BuildCanonicalPayload(contentTypeKey, siteRootKey, culture, mappings);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        int value = BitConverter.ToInt32(hash, 0) & int.MaxValue;
        return value == 0 ? 1 : value;
    }

    /// <summary>Canonical payload for tests and diagnostics (order-stable).</summary>
    public static string BuildCanonicalPayload(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<SemanticMappingView> mappings)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        var sb = new StringBuilder(256 + mappings.Count * 96);
        sb.Append("effective-mapping|");
        sb.Append(contentTypeKey.ToString("N"));
        sb.Append('|');
        sb.Append(siteRootKey.ToString("N"));
        sb.Append('|');
        sb.Append((culture ?? string.Empty).Trim().ToLowerInvariant());

        foreach (SemanticMappingView m in mappings
                     .OrderBy(x => x.Role, StringComparer.Ordinal)
                     .ThenBy(x => x.Id)
                     .ThenBy(x => x.PropertyAlias ?? string.Empty, StringComparer.Ordinal))
        {
            sb.Append('|');
            sb.Append(m.Id.ToString("N"));
            sb.Append('|');
            sb.Append(m.Role);
            sb.Append('|');
            sb.Append(m.Disposition);
            sb.Append('|');
            sb.Append(m.ScopeKind);
            sb.Append('|');
            sb.Append(m.SiteRootKey.ToString("N"));
            sb.Append('|');
            sb.Append(m.ContentTypeKey.ToString("N"));
            sb.Append('|');
            sb.Append((m.Culture ?? string.Empty).Trim().ToLowerInvariant());
            sb.Append('|');
            sb.Append(m.PropertyTypeKey?.ToString("N") ?? "-");
            sb.Append('|');
            sb.Append(m.PropertyAlias ?? string.Empty);
            sb.Append('|');
            sb.Append(m.BindingFingerprint ?? string.Empty);
            sb.Append('|');
            sb.Append(m.Status);
            sb.Append('|');
            sb.Append(m.Confidence);
            sb.Append('|');
            sb.Append(m.Revision);
            sb.Append('|');
            sb.Append(m.IsWriteEligible ? '1' : '0');
            sb.Append('|');
            sb.Append(m.Source);
        }

        return sb.ToString();
    }
}
