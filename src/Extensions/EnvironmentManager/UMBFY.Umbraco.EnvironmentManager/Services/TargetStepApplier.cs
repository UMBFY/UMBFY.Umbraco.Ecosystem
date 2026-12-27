using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Applies one planned step to the environment it is meant for: this site directly, any other site through its
/// mutation/step endpoint. Deploying and rolling back both go through here, so neither can end up on the wrong site.
/// </summary>
public sealed class TargetStepApplier(
    ISchemaMutationAdapter local,
    IRemoteMutationStepClient remote,
    IEnvironmentCredentialStore credentials,
    IOptionsMonitor<EnvironmentManagerOptions> options)
{
    /// <summary>
    /// <see cref="RunId"/> is the deployment or recovery it belongs to. With the step fingerprint, it makes a repeat harmless.
    /// </summary>
    public sealed record Step(
        Guid RunId,
        string StepFingerprint,
        PlanOperation Operation,
        SnapshotItemKind Kind,
        string Identity,
        string? LogicalAlias,
        string? ExpectedFingerprint,
        string? CanonicalData);

    public bool IsThisSite(ManagedEnvironment target) => DeploymentRuleResolver.IsThisSite(target, options.CurrentValue);

    public async Task<StepResult> ApplyAsync(
        ManagedEnvironment? target,
        string? expectedTargetIdentity,
        Step step,
        CancellationToken cancellationToken = default)
    {
        if (target is null)
        {
            return Refuse(step, "The target environment has been removed.");
        }

        if (step.Operation is PlanOperation.Create or PlanOperation.Update && string.IsNullOrWhiteSpace(step.CanonicalData))
        {
            return Refuse(step, "Source canonical payload is missing.");
        }

        if (IsThisSite(target))
        {
            return step.Operation switch
            {
                PlanOperation.Create => await local
                    .CreateAsync(step.Kind, step.Identity, step.LogicalAlias, step.CanonicalData!, cancellationToken)
                    .ConfigureAwait(false),
                PlanOperation.Update => await local
                    .UpdateAsync(
                        step.Kind,
                        step.Identity,
                        step.LogicalAlias,
                        step.ExpectedFingerprint ?? string.Empty,
                        step.CanonicalData!,
                        cancellationToken)
                    .ConfigureAwait(false),
                PlanOperation.Delete => await local
                    .DeleteAsync(step.Kind, step.Identity, step.LogicalAlias, step.ExpectedFingerprint ?? string.Empty, cancellationToken)
                    .ConfigureAwait(false),
                _ => Refuse(step, "Unsupported operation", DeploymentFailureCode.CapabilityUnsupported),
            };
        }

        string? apiKey = null;
        if (target.Connection.AuthenticationType == AuthenticationType.ApiKey)
        {
            if (string.IsNullOrWhiteSpace(target.Connection.CredentialReference))
            {
                return Refuse(step, "API key is not configured for the target.");
            }

            apiKey = await credentials
                .GetApiKeyAsync(target.Id, target.Connection.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
        }

        return await remote
            .ExecuteAsync(
                new RemoteConnectionRequest(target.Endpoint!, target.Connection.AuthenticationType, apiKey),
                new RemoteMutationStepRequest(
                    step.RunId,
                    step.StepFingerprint,
                    expectedTargetIdentity
                        ?? target.Connection.VerifiedRemoteIdentity
                        ?? target.Connection.ExpectedRemoteIdentity
                        ?? string.Empty,
                    step.Operation,
                    step.Kind,
                    step.Identity,
                    step.LogicalAlias,
                    step.ExpectedFingerprint,
                    step.CanonicalData),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static StepResult Refuse(Step step, string message, DeploymentFailureCode code = DeploymentFailureCode.PlanInvalid) =>
        new(false, step.Operation, step.Kind, step.Identity, null, step.ExpectedFingerprint, null, message, code);
}
