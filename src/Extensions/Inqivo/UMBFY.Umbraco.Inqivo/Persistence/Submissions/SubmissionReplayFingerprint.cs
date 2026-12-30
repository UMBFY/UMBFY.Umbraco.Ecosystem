using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.Inqivo.Persistence.Submissions;

internal static class SubmissionReplayFingerprint
{
    // The source is a random protected-context GUID scoped to a form and site, never a payload hash.
    internal static string Create(Guid siteRootKey, Guid formId, Guid idempotencyKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{siteRootKey:D}:{formId:D}:{idempotencyKey:D}")));
}
