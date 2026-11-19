using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

public sealed partial class EnvironmentManagerLiveValidationService
{
    private static readonly Guid Env15BootstrapTargetId = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0015");

    public async Task<LiveLicensingProofResult> RunLicensingProofAsync(
        string? signedEnvelopeJson = null,
        CancellationToken cancellationToken = default)
    {
        EnsureLiveValidationEnabled();
        EnsureRuntimeRun();
        cancellationToken.ThrowIfCancellationRequested();

        if (_licenses is null || _entitlements is null || _licenseValidator is null)
        {
            return FailedLicensing("Licensing services are not registered.");
        }

        await _licenses.ClearAsync("env15-live-validation", cancellationToken).ConfigureAwait(false);

        EntitlementDecision freeDash = await _entitlements
            .EvaluateAsync(
                EnvironmentManagerConstants.PackageId,
                EnvironmentManagerCapabilities.Dashboard,
                cancellationToken)
            .ConfigureAwait(false);
        EntitlementDecision paidDenied = await _entitlements
            .EvaluateAsync(
                EnvironmentManagerConstants.PackageId,
                EnvironmentManagerCapabilities.PromotionExecute,
                cancellationToken)
            .ConfigureAwait(false);

        bool freeOk = freeDash.Allowed;
        bool paidDeniedOk = !paidDenied.Allowed;

        string? envelope = signedEnvelopeJson;
        if (string.IsNullOrWhiteSpace(envelope))
        {
            envelope = TryCreateSignedTestEnvelope(
                EnvironmentManagerEntitlementPolicy.EditionProfessional,
                EnvironmentManagerEntitlementPolicy
                    .CapabilitiesForEdition(EnvironmentManagerEntitlementPolicy.EditionProfessional)
                    .ToArray());
        }

        bool activated = false;
        bool paidAllowed = false;
        string? edition = null;
        if (!string.IsNullOrWhiteSpace(envelope))
        {
            LicenseActivationResult activation = await _licenses
                .ActivateAsync(envelope, "env15-live-validation", cancellationToken)
                .ConfigureAwait(false);
            activated = activation.Succeeded;
            if (activated)
            {
                EntitlementDecision paid = await _entitlements
                    .EvaluateAsync(
                        EnvironmentManagerConstants.PackageId,
                        EnvironmentManagerCapabilities.PromotionExecute,
                        cancellationToken)
                    .ConfigureAwait(false);
                paidAllowed = paid.Allowed;
                edition = paid.Edition;
            }
        }

        bool invalidRejected = false;
        bool wrongProductRejected = false;
        bool expiredRejected = false;
        string? valid = TryCreateSignedTestEnvelope(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute]);
        if (valid is not null)
        {
            using var doc = JsonDocument.Parse(valid);
            string payloadB64 = doc.RootElement.GetProperty("payload").GetString()!;
            byte[] payload = Base64UrlDecode(payloadB64);
            string tamperedJson = Encoding.UTF8.GetString(payload)
                .Replace("Professional", "Enterprise", StringComparison.Ordinal);
            string tampered = valid.Replace(
                payloadB64,
                Base64UrlEncode(Encoding.UTF8.GetBytes(tamperedJson)),
                StringComparison.Ordinal);
            invalidRejected = !_licenseValidator
                .Validate(tampered, EnvironmentManagerConstants.PackageId, DateTimeOffset.UtcNow)
                .IsValid;

            string? wrong = TryCreateSignedTestEnvelope(
                EnvironmentManagerEntitlementPolicy.EditionProfessional,
                [EnvironmentManagerCapabilities.PromotionExecute],
                productId: "UMBFY.Umbraco.ContentGuard");
            wrongProductRejected = wrong is not null
                && !_licenseValidator
                    .Validate(wrong, EnvironmentManagerConstants.PackageId, DateTimeOffset.UtcNow)
                    .IsValid;

            string? expired = TryCreateSignedTestEnvelope(
                EnvironmentManagerEntitlementPolicy.EditionProfessional,
                [EnvironmentManagerCapabilities.PromotionExecute],
                expiresUtc: DateTimeOffset.UtcNow.AddDays(-1));
            expiredRejected = expired is not null
                && !_licenseValidator
                    .Validate(expired, EnvironmentManagerConstants.PackageId, DateTimeOffset.UtcNow)
                    .IsValid;
        }

        await _licenses.ClearAsync("env15-live-validation", cancellationToken).ConfigureAwait(false);
        EntitlementDecision afterClear = await _entitlements
            .EvaluateAsync(
                EnvironmentManagerConstants.PackageId,
                EnvironmentManagerCapabilities.PromotionExecute,
                cancellationToken)
            .ConfigureAwait(false);
        bool clearedOk = !afterClear.Allowed;

        bool succeeded = freeOk
                         && paidDeniedOk
                         && activated
                         && paidAllowed
                         && invalidRejected
                         && wrongProductRejected
                         && expiredRejected
                         && clearedOk;

        string detail = succeeded
            ? "LIVE LICENSING: PASS (Free allow + paid deny + signed Professional + negatives + clear)"
            : $"LIVE LICENSING: FAIL free={freeOk} paidDenied={paidDeniedOk} activated={activated} paidAllowed={paidAllowed} invalid={invalidRejected} wrongProduct={wrongProductRejected} expired={expiredRejected} cleared={clearedOk} envelopePresent={!string.IsNullOrWhiteSpace(envelope)}";

        return new LiveLicensingProofResult(
            succeeded,
            freeOk,
            paidDeniedOk,
            activated,
            paidAllowed,
            invalidRejected,
            wrongProductRejected,
            expiredRejected,
            clearedOk,
            edition,
            detail);
    }

    public Task<LiveMutationCoverageProofResult> RunMutationCoverageProofAsync(
        CancellationToken cancellationToken = default)
    {
        EnsureLiveValidationEnabled();
        cancellationToken.ThrowIfCancellationRequested();

        var supported = new List<string>();
        var notSupported = new List<string>();
        foreach (SnapshotItemKind kind in Enum.GetValues<SnapshotItemKind>())
        {
            foreach (PlanOperation op in new[] { PlanOperation.Create, PlanOperation.Update, PlanOperation.Delete })
            {
                string cell = $"{kind}.{op}";
                if (MutationSupportMatrix.IsSupported(kind, op))
                {
                    supported.Add(cell);
                }
                else
                {
                    notSupported.Add(cell);
                }
            }
        }

        bool usyncAbsent = AppDomain.CurrentDomain.GetAssemblies()
            .All(a =>
            {
                string name = a.GetName().Name ?? string.Empty;
                return !name.Contains("uSync", StringComparison.OrdinalIgnoreCase)
                       && !name.Contains("Jumoo", StringComparison.OrdinalIgnoreCase);
            });

        bool succeeded = supported.Count > 0 && usyncAbsent;
        return Task.FromResult(new LiveMutationCoverageProofResult(
            succeeded,
            supported,
            notSupported,
            usyncAbsent,
            succeeded
                ? $"MUTATION COVERAGE: {supported.Count} supported CUD cells; {notSupported.Count} not supported; uSync absent={usyncAbsent}"
                : "MUTATION COVERAGE: FAIL"));
    }

    public async Task<LiveBootstrapExecuteProofResult> RunBootstrapExecuteProofAsync(
        Uri remoteEndpoint,
        string remoteApiKey,
        string expectedRemoteIdentity,
        CancellationToken cancellationToken = default)
    {
        EnsureLiveValidationEnabled();
        EnsureRuntimeRun();
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(remoteApiKey) || string.IsNullOrWhiteSpace(expectedRemoteIdentity))
        {
            return FailedBootstrapExecute("Remote endpoint, API key, and expected identity are required.");
        }

        LiveValidationSeedResult seed = await SeedControlledSchemaAsync(cancellationToken).ConfigureAwait(false);
        if (!seed.Succeeded)
        {
            return FailedBootstrapExecute($"Source seed failed: {seed.Detail}");
        }

        string? envelope = TryCreateSignedTestEnvelope(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            EnvironmentManagerEntitlementPolicy
                .CapabilitiesForEdition(EnvironmentManagerEntitlementPolicy.EditionProfessional)
                .ToArray());
        if (envelope is not null && _licenses is not null)
        {
            await _licenses.ActivateAsync(envelope, "env15-bootstrap", cancellationToken).ConfigureAwait(false);
        }

        const string requester = "env15-planner";
        const string approver = "env15-approver";
        const string executor = "env15-executor";
        const string verifier = "env15-verifier";

        Guid sourceEnvId = await EnsureLocalEnvironmentAsync(cancellationToken).ConfigureAwait(false);
        await UpsertRemoteEnvironmentAsync(
                Env15BootstrapTargetId,
                "ENV15 Bootstrap Target",
                remoteEndpoint,
                remoteApiKey,
                expectedRemoteIdentity,
                cancellationToken)
            .ConfigureAwait(false);

        try
        {
            BootstrapPreview preview = await _bootstrap
                .PreviewAsync(sourceEnvId, Env15BootstrapTargetId, requester, cancellationToken)
                .ConfigureAwait(false);
            bool previewOk = preview.IsBootstrapCandidate
                             || preview.TargetManagedItemCount
                             <= EnvironmentManagerConstants.BootstrapNearZeroManagedItemThreshold;

            PromotionPlan plan = await _bootstrap
                .GenerateBootstrapPlanAsync(sourceEnvId, Env15BootstrapTargetId, requester, cancellationToken)
                .ConfigureAwait(false);
            bool planOk = plan.Steps.Count > 0;
            plan = await _planStore.SaveAsync(plan, cancellationToken).ConfigureAwait(false);

            await ApprovePlanAsync(plan, requester, approver, cancellationToken).ConfigureAwait(false);
            bool approveOk = true;

            Deployment deployment = await _execution
                .ExecuteAsync(plan.Id, executor, productionConfirmed: false, cancellationToken)
                .ConfigureAwait(false);
            bool executeOk = deployment.Status is DeploymentStatus.Succeeded or DeploymentStatus.PartiallyApplied;

            DeploymentVerification verification = await _verification
                .VerifyAsync(deployment.Id, verifier, cancellationToken)
                .ConfigureAwait(false);
            bool verifyOk = verification.Status is VerificationStatus.Verified
                            or VerificationStatus.VerifiedWithWarnings;

            bool succeeded = previewOk && planOk && approveOk && executeOk && verifyOk;
            return new LiveBootstrapExecuteProofResult(
                succeeded,
                previewOk,
                planOk,
                approveOk,
                executeOk,
                verifyOk,
                plan.Steps.Count,
                plan.PlanFingerprint,
                deployment.Status.ToString(),
                verification.Status.ToString(),
                succeeded
                    ? "LIVE BOOTSTRAP EXECUTE: PASS"
                    : $"LIVE BOOTSTRAP EXECUTE: FAIL preview={previewOk} candidate={preview.IsBootstrapCandidate} targetManaged={preview.TargetManagedItemCount} plan={planOk} approve={approveOk} execute={executeOk} verify={verifyOk} steps={plan.Steps.Count} deploy={deployment.Status} verifyStatus={verification.Status}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "ENV-15 bootstrap execute proof failed.");
            return FailedBootstrapExecute(ex.Message);
        }
    }

    private string? TryCreateSignedTestEnvelope(
        string edition,
        IReadOnlyList<string> capabilities,
        string? productId = null,
        DateTimeOffset? expiresUtc = null)
    {
        string? path = _options.CurrentValue.LiveValidation.TestLicensePrivateKeyPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            RSA rsa = RSA.Create();
            rsa.ImportFromPem(File.ReadAllText(path));
            var payload = new SignedLicensePayload
            {
                LicenseId = Guid.NewGuid().ToString("D"),
                ProductId = productId ?? EnvironmentManagerConstants.PackageId,
                Edition = edition,
                Capabilities = capabilities.ToArray(),
                IssuedUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
                ExpiresUtc = expiresUtc ?? DateTimeOffset.UtcNow.AddDays(30),
                KeyId = EnvironmentManagerTrustedKeys.TestKeyId,
                LicensedSiteAllowance = 1,
            };
            return RsaSignedLicenseValidator.CreateEnvelopeJson(
                payload,
                rsa,
                EnvironmentManagerTrustedKeys.TestKeyId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ENV-15 could not sign test license envelope.");
            return null;
        }
    }

    private static LiveLicensingProofResult FailedLicensing(string detail) =>
        new(false, false, false, false, false, false, false, false, false, null, detail);

    private static LiveBootstrapExecuteProofResult FailedBootstrapExecute(string detail) =>
        new(false, false, false, false, false, false, 0, null, null, null, detail);

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        string s = input.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }

        return Convert.FromBase64String(s);
    }
}
