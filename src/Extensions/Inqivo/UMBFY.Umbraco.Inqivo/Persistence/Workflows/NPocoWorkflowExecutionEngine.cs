using System.Diagnostics.CodeAnalysis;
using NPoco;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Workflows;

internal sealed record WorkflowLease(Guid SiteRootKey, Guid FormId, Guid QueueId, Guid ExecutionId,
    Guid StepId, Guid ActionId, Guid Token, int Attempt, DateTime ExpiresUtc, string ProviderAlias);

/// <summary>Only stable workflow identities and metadata; never submission values or destinations.</summary>
internal sealed record WorkflowStepContext(Guid ExecutionId, Guid ActionId, string ProviderAlias, int StepNumber, int Attempt);

internal sealed record EmailPreparation(WorkflowProcessResult Result, WorkflowEmailMessage? Message = null);
internal sealed record WebhookPreparation(WorkflowProcessResult Result, WorkflowWebhookRequest? Request = null);

internal enum WorkflowStepOutcome { Succeeded, RetryableFailure, PermanentFailure }
internal enum WorkflowProcessResult { NoWork, LeaseLost, Advanced, Completed, RetryScheduled, DeadLettered }

/// <summary>
/// Durable, site-scoped one-step pump. The scheduled path only claims executable actions.
/// Each claim and checkpoint is a separate transaction under the same form fence as acceptance/erasure.
/// </summary>
internal sealed class NPocoWorkflowExecutionEngine(IScopeProvider scopeProvider, WorkflowActionCatalog catalog, TimeProvider clock)
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;
    private const string Workflows = InqivoPersistenceConstants.WorkflowVersionTableName;
    private const string Executions = InqivoPersistenceConstants.WorkflowExecutionTableName;
    private const string Outbox = InqivoPersistenceConstants.WorkflowOutboxTableName;
    private const string Steps = InqivoPersistenceConstants.WorkflowStepTableName;
    internal const int MaxAttemptsPerStep = 3;
    internal const int LeaseSeconds = 60;
    private const int CandidateLimit = 32;

    private sealed record Work(InqivoWorkflowOutboxDto Queue, InqivoWorkflowExecutionDto Execution);
    private sealed record Plan(InqivoWorkflowStepDto Step, WorkflowAction Action, bool IsLast, FormDefinition Form, Guid FormVersionId);

    /// <summary>Run one bounded metadata-only step. The supplied test/internal callback must be pure,
    /// synchronous and fast; it must never perform external delivery or other side effects.
    /// No callback is invoked for an erased, corrupt, or stale lease.</summary>
    public WorkflowProcessResult ProcessNext(Guid siteRootKey, Func<WorkflowStepContext, WorkflowStepOutcome> executeMetadata)
    {
        ArgumentNullException.ThrowIfNull(executeMetadata);
        WorkflowLease? lease = TryClaimDue(siteRootKey);
        return lease is null ? WorkflowProcessResult.NoWork : ProcessClaim(lease, executeMetadata);
    }

    /// <summary>Scheduled path: never consume an attempt for an unavailable executable action.
    /// The caller keeps a bounded rotating page per configured site so unavailable work cannot
    /// permanently hide later runnable work. Only metadata-only executors are eligible here.</summary>
    public WorkflowProcessResult ProcessNextAvailable(Guid siteRootKey, WorkflowMetadataExecutors executors, ref int candidatePage)
    {
        ArgumentNullException.ThrowIfNull(executors);
        if (!executors.HasAny)
            return WorkflowProcessResult.NoWork;

        WorkflowLease? lease = ClaimNextAvailable(siteRootKey, alias => !WorkflowEmailPolicy.IsEmailAction(alias) && alias != WorkflowLeadPolicy.Alias && alias != WorkflowWebhookPolicy.Alias && executors.CanExecute(alias), ref candidatePage);
        return lease is null ? WorkflowProcessResult.NoWork : ProcessClaim(lease, executors.Execute);
    }

    internal WorkflowLease? ClaimNextAvailable(Guid siteRootKey, Func<string, bool> canExecute, ref int candidatePage)
    {
        candidatePage = Math.Max(1, candidatePage);
        WorkflowLease? lease = TryClaimDue(siteRootKey, canExecute, candidatePage, out bool hasMore);
        candidatePage = lease is null && hasMore && candidatePage < int.MaxValue ? candidatePage + 1 : 1;
        return lease;
    }

    public WorkflowLease? TryClaimDue(Guid siteRootKey) => TryClaimDue(siteRootKey, null, 1, out _);

    private WorkflowLease? TryClaimDue(Guid siteRootKey, Func<string, bool>? canExecute, int candidatePage, out bool hasMore)
    {
        if (siteRootKey == Guid.Empty)
            throw new ArgumentException("A verified site is required.", nameof(siteRootKey));

        // Discover bounded candidates without retaining read locks. Under the form fence below,
        // revalidate the submission, exact snapshot, checkpoint ledger and due/lease predicates.
        IReadOnlyList<WorkflowDueCandidate> candidates;
        using (IScope scan = scopeProvider.CreateScope())
        {
            Page<WorkflowDueCandidate> page = scan.Database.Page<WorkflowDueCandidate>(candidatePage, CandidateLimit, new Sql(
                $@"SELECT q.id AS QueueId, e.id AS ExecutionId, s.formId AS FormId
FROM {Outbox} q INNER JOIN {Executions} e ON e.id = q.executionId
INNER JOIN {Submissions} s ON s.id = e.submissionId
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.siteRootKey = @0 AND q.availableUtc <= @1 AND (q.leaseExpiresUtc IS NULL OR q.leaseExpiresUtc <= @1)
ORDER BY q.availableUtc, q.id", siteRootKey, Now()));
            candidates = page.Items;
            hasMore = page.TotalItems > (long)candidatePage * CandidateLimit;
            scan.Complete();
        }

        foreach (WorkflowDueCandidate candidate in candidates)
        {
            using IScope scope = scopeProvider.CreateScope();
            if (!LockForm(scope, siteRootKey, candidate.FormId))
                continue;
            DateTime now = Now();
            Work? work = ReadOwnedWork(scope, siteRootKey, candidate);
            if (work is null || work.Queue.AvailableUtc > now || work.Queue.LeaseExpiresUtc > now)
                continue;

            if (!TryReadPlan(scope, candidate.FormId, work, out Plan? plan))
            {
                DeadLetterInvalid(scope, work, now);
                scope.Complete();
                continue;
            }
            // An external dispatch already reserved is never retried, regardless of provider availability.
            WorkflowFailureCode? unknown = plan!.Step.FailureCode switch
            {
                (int)WorkflowFailureCode.EmailDispatchStarted => WorkflowFailureCode.EmailOutcomeUnknown,
                (int)WorkflowFailureCode.WebhookDispatchStarted => WorkflowFailureCode.WebhookOutcomeUnknown,
                _ => null,
            };
            if (unknown is WorkflowFailureCode failure)
            {
                FinishFailed(scope, work, plan.Step, failure, now);
                scope.Complete();
                continue;
            }

            // Validate availability under the same fence, before a claim or attempt mutation.
            // A descriptor is not an executable provider; suspended work retains its existing state.
            if (canExecute is not null && !canExecute(plan!.Action.ProviderAlias))
                continue;

            InqivoWorkflowStepDto step = plan!.Step;
            // A crash consumes its persisted attempt. After the last expired lease, retain the
            // failed ledger rather than allowing an unbounded storm of repeated claims.
            if (step.AttemptCount >= MaxAttemptsPerStep)
            {
                FinishFailed(scope, work, step, WorkflowFailureCode.AttemptsExhausted, now);
                scope.Complete();
                continue;
            }

            Guid token = Guid.NewGuid();
            DateTime expires = now.AddSeconds(LeaseSeconds);
            int claimed = scope.Database.Execute(
                $@"UPDATE {Outbox} SET leaseToken = @0, leaseExpiresUtc = @1
WHERE id = @2 AND executionId = @3 AND availableUtc <= @4
AND (leaseExpiresUtc IS NULL OR leaseExpiresUtc <= @4)", token, expires, work.Queue.Id, work.Execution.Id, now);
            if (claimed != 1)
                continue;

            int attempt = step.AttemptCount + 1;
            SetStep(scope, step.Id, WorkflowRunState.Running, attempt, now, null, null);
            SetExecution(scope, work.Execution.Id, WorkflowRunState.Running, work.Execution.AttemptCount + 1, now, null, null);
            scope.Complete();
            return new(siteRootKey, candidate.FormId, work.Queue.Id, work.Execution.Id, step.Id, step.ActionId, token, attempt, expires, plan.Action.ProviderAlias);
        }
        return null;
    }

    public WorkflowProcessResult ProcessClaim(WorkflowLease lease, Func<WorkflowStepContext, WorkflowStepOutcome> executeMetadata, Func<bool>? stillEntitled = null)
    {
        ArgumentNullException.ThrowIfNull(lease);
        ArgumentNullException.ThrowIfNull(executeMetadata);
        if (lease.SiteRootKey == Guid.Empty || lease.FormId == Guid.Empty || lease.Token == Guid.Empty)
            return WorkflowProcessResult.LeaseLost;

        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId))
            return WorkflowProcessResult.LeaseLost;
        DateTime now = Now();
        Work? work = ReadOwnedWork(scope, lease.SiteRootKey,
            new WorkflowDueCandidate { FormId = lease.FormId, QueueId = lease.QueueId, ExecutionId = lease.ExecutionId });
        if (work is null || work.Queue.LeaseToken != lease.Token || work.Queue.LeaseExpiresUtc != lease.ExpiresUtc
            || work.Queue.LeaseExpiresUtc <= now || work.Queue.AvailableUtc > now)
            return WorkflowProcessResult.LeaseLost;

        if (!TryReadPlan(scope, lease.FormId, work, out Plan? plan))
        {
            DeadLetterInvalid(scope, work, now);
            scope.Complete();
            return WorkflowProcessResult.DeadLettered;
        }

        InqivoWorkflowStepDto step = plan!.Step;
        if (work.Execution.Status != (int)WorkflowRunState.Running || step.Id != lease.StepId
            || step.ActionId != lease.ActionId || step.AttemptCount != lease.Attempt
            || plan.Action.ProviderAlias != lease.ProviderAlias || step.FailureCode is not null
            || WorkflowEmailPolicy.IsEmailAction(plan.Action.ProviderAlias) || plan.Action.ProviderAlias == WorkflowLeadPolicy.Alias
            || plan.Action.ProviderAlias == WorkflowWebhookPolicy.Alias)
            return WorkflowProcessResult.LeaseLost;

        if (stillEntitled?.Invoke() == false)
        {
            WorkflowProcessResult deferred = DeferUnstarted(scope, work, plan, Now());
            scope.Complete();
            return deferred;
        }

        // This is intentionally limited to a pure metadata callback under the form fence so erasure
        // cannot interleave between validation and invocation. Never use this contract for I/O.
        WorkflowStepOutcome outcome;
        try
        {
            outcome = executeMetadata(new(work.Execution.Id, step.ActionId, plan.Action.ProviderAlias, step.StepNumber, step.AttemptCount));
        }
        catch (Exception)
        {
            // Do not persist exception text, provider results or submitted data.
            outcome = WorkflowStepOutcome.RetryableFailure;
        }

        now = Now();
        if (work.Queue.LeaseExpiresUtc <= now)
            return WorkflowProcessResult.LeaseLost;

        WorkflowProcessResult result = FinishOutcome(scope, work, plan, outcome, now);
        scope.Complete();
        return result;
    }

    // Reserve dispatch under the same form fence as erasure. No network I/O while the fence is held.
    internal EmailPreparation PrepareEmail(WorkflowLease lease, WorkflowEmailPolicy policy)
    {
        if (policy.SiteRootKey != lease.SiteRootKey)
            return new(WorkflowProcessResult.LeaseLost);
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan!.Step.FailureCode is not null || !policy.CanExecute(plan.Action.ProviderAlias))
            return new(WorkflowProcessResult.LeaseLost);

        if (!TryReadFields(scope, lease, work!, plan, out IReadOnlyList<SubmissionFieldInput> fields))
        {
            FinishFailed(scope, work!, plan.Step, WorkflowFailureCode.InvalidStoredDefinition, Now());
            scope.Complete();
            return new(WorkflowProcessResult.DeadLettered);
        }

        WorkflowEmailMessage? message = policy.CreateMessage(plan.Action, fields);
        DateTime now = Now();
        if (work.Queue.LeaseExpiresUtc <= now)
            return new(WorkflowProcessResult.LeaseLost);
        if (message is null)
        {
            FinishFailed(scope, work, plan.Step, WorkflowFailureCode.Permanent, now);
            scope.Complete();
            return new(WorkflowProcessResult.DeadLettered);
        }

        SetStep(scope, plan.Step.Id, WorkflowRunState.Running, plan.Step.AttemptCount, now, null, WorkflowFailureCode.EmailDispatchStarted);
        SetExecution(scope, work.Execution.Id, WorkflowRunState.Running, work.Execution.AttemptCount, now, null, WorkflowFailureCode.EmailDispatchStarted);
        scope.Complete();
        return new(WorkflowProcessResult.Advanced, message);
    }

    // Reserve the webhook before HTTP I/O. The stable delivery ID is the existing step key.
    // The immutable submission is validated, but no submitted values are copied into the envelope.
    internal WebhookPreparation PrepareWebhook(WorkflowLease lease, WorkflowWebhookPolicy policy, Func<bool>? stillEntitled = null)
    {
        if (policy.SiteRootKey != lease.SiteRootKey || lease.ProviderAlias != WorkflowWebhookPolicy.Alias)
            return new(WorkflowProcessResult.LeaseLost);
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan.Step.FailureCode is not null || plan.Action.ProviderAlias != WorkflowWebhookPolicy.Alias)
            return new(WorkflowProcessResult.LeaseLost);

        if (!TryReadFields(scope, lease, work, plan, out _))
        {
            FinishFailed(scope, work, plan.Step, WorkflowFailureCode.InvalidStoredDefinition, Now());
            scope.Complete();
            return new(WorkflowProcessResult.DeadLettered);
        }
        DateTime now = Now();
        if (work.Queue.LeaseExpiresUtc <= now)
            return new(WorkflowProcessResult.LeaseLost);
        if (stillEntitled?.Invoke() == false)
        {
            WorkflowProcessResult deferred = DeferUnstarted(scope, work, plan, now);
            scope.Complete();
            return new(deferred);
        }
        WorkflowWebhookRequest request = policy.CreateRequest(plan.Step.Id, lease.FormId, plan.FormVersionId, now);
        SetStep(scope, plan.Step.Id, WorkflowRunState.Running, plan.Step.AttemptCount, now, null, WorkflowFailureCode.WebhookDispatchStarted);
        SetExecution(scope, work.Execution.Id, WorkflowRunState.Running, work.Execution.AttemptCount, now, null, WorkflowFailureCode.WebhookDispatchStarted);
        scope.Complete();
        return new(WorkflowProcessResult.Advanced, request);
    }

    internal WorkflowProcessResult CompleteWebhook(WorkflowLease lease, bool delivered)
    {
        if (lease.ProviderAlias != WorkflowWebhookPolicy.Alias)
            return WorkflowProcessResult.LeaseLost;
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan.Step.FailureCode != (int)WorkflowFailureCode.WebhookDispatchStarted)
            return WorkflowProcessResult.LeaseLost;
        DateTime now = Now();
        WorkflowProcessResult result;
        if (delivered)
            result = FinishOutcome(scope, work, plan, WorkflowStepOutcome.Succeeded, now);
        else
        {
            FinishFailed(scope, work, plan.Step, WorkflowFailureCode.WebhookOutcomeUnknown, now);
            result = WorkflowProcessResult.DeadLettered;
        }
        scope.Complete();
        return result;
    }

    // Database-only action: source validation, CRM creation, provenance, association and success
    // checkpoint commit together. Any exception or expired lease rolls back every business write.
    internal WorkflowProcessResult ProcessLead(WorkflowLease lease, WorkflowLeadPolicy policy, Func<bool>? stillEntitled = null)
    {
        if (policy.SiteRootKey != lease.SiteRootKey || lease.ProviderAlias != WorkflowLeadPolicy.Alias)
            return WorkflowProcessResult.LeaseLost;
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan.Step.FailureCode is not null || plan.Action.ProviderAlias != WorkflowLeadPolicy.Alias)
            return WorkflowProcessResult.LeaseLost;

        if (!TryReadFields(scope, lease, work, plan, out IReadOnlyList<SubmissionFieldInput> fields))
        {
            FinishFailed(scope, work, plan.Step, WorkflowFailureCode.InvalidStoredDefinition, Now());
            scope.Complete();
            return WorkflowProcessResult.DeadLettered;
        }

        DateTime now = Now();
        if (work.Queue.LeaseExpiresUtc <= now)
            return WorkflowProcessResult.LeaseLost;
        if (stillEntitled?.Invoke() == false)
        {
            WorkflowProcessResult deferred = DeferUnstarted(scope, work, plan, now);
            scope.Complete();
            return deferred;
        }
        WorkflowLeadValues? values = policy.ReadValues(plan.Action, fields);
        bool success = WorkflowLeadOriginStore.Create(scope, lease.SiteRootKey, work.Execution.SubmissionId, values, now);
        now = Now();
        if (work.Queue.LeaseExpiresUtc <= now)
            return WorkflowProcessResult.LeaseLost;
        WorkflowProcessResult result = FinishOutcome(scope, work, plan,
            success ? WorkflowStepOutcome.Succeeded : WorkflowStepOutcome.PermanentFailure, now);
        scope.Complete();
        return result;
    }

    private static bool TryReadFields(IScope scope, WorkflowLease lease, Work work, Plan plan, out IReadOnlyList<SubmissionFieldInput> fields)
    {
        fields = [];
        InqivoSubmissionDto? receipt = scope.Database.FirstOrDefault<InqivoSubmissionDto>(new Sql(
            $"SELECT * FROM {Submissions} WHERE id = @0 AND siteRootKey = @1 AND formId = @2 AND formVersionId = @3",
            work.Execution.SubmissionId, lease.SiteRootKey, lease.FormId, plan.FormVersionId));
        Page<InqivoConsentDto> evidence = scope.Database.Page<InqivoConsentDto>(1, FormDefinitionValidator.MaxFields + 1, new Sql(
            $"SELECT * FROM {InqivoPersistenceConstants.ConsentTableName} WHERE submissionId = @0 ORDER BY fieldId", work.Execution.SubmissionId));
        return receipt is not null && evidence.TotalItems <= FormDefinitionValidator.MaxFields
            && SubmissionSnapshotReader.TryRead(plan.Form, receipt.ValuesSchemaVersion, receipt.ValuesJson,
                evidence.Items.Select(row => new ConsentEvidence(row.FieldId, row.Granted, row.Label, row.HelpText)).ToArray(), out fields);
    }

    internal WorkflowProcessResult CompleteEmail(WorkflowLease lease, bool delivered)
    {
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan!.Step.FailureCode != (int)WorkflowFailureCode.EmailDispatchStarted)
            return WorkflowProcessResult.LeaseLost;

        DateTime now = Now();
        WorkflowProcessResult result;
        if (delivered)
            result = FinishOutcome(scope, work!, plan, WorkflowStepOutcome.Succeeded, now);
        else
        {
            FinishFailed(scope, work!, plan.Step, WorkflowFailureCode.EmailOutcomeUnknown, now);
            result = WorkflowProcessResult.DeadLettered;
        }
        scope.Complete();
        return result;
    }

    private bool TryReadClaim(IScope scope, WorkflowLease lease, [NotNullWhen(true)] out Work? work, [NotNullWhen(true)] out Plan? plan)
    {
        plan = null;
        work = ReadOwnedWork(scope, lease.SiteRootKey, new WorkflowDueCandidate
        {
            FormId = lease.FormId, QueueId = lease.QueueId, ExecutionId = lease.ExecutionId,
        });
        DateTime now = Now();
        return work is not null && lease.Token != Guid.Empty && work.Queue.LeaseToken == lease.Token
            && work.Queue.LeaseExpiresUtc == lease.ExpiresUtc && work.Queue.LeaseExpiresUtc > now
            && work.Queue.AvailableUtc <= now && TryReadPlan(scope, lease.FormId, work, out plan)
            && work.Execution.Status == (int)WorkflowRunState.Running && plan is not null && plan.Step.Id == lease.StepId
            && plan.Step.ActionId == lease.ActionId && plan.Step.AttemptCount == lease.Attempt
            && plan.Action.ProviderAlias == lease.ProviderAlias;
    }

    /// <summary>Undo only this unstarted paid claim. Never refund an earlier attempt or a reserved dispatch.</summary>
    internal WorkflowProcessResult DeferUnstartedClaim(WorkflowLease lease)
    {
        if (WorkflowEmailPolicy.IsEmailAction(lease.ProviderAlias))
            return WorkflowProcessResult.LeaseLost;
        using IScope scope = scopeProvider.CreateScope();
        if (!LockForm(scope, lease.SiteRootKey, lease.FormId)
            || !TryReadClaim(scope, lease, out Work? work, out Plan? plan)
            || plan.Step.FailureCode is not null)
            return WorkflowProcessResult.LeaseLost;

        WorkflowProcessResult result = DeferUnstarted(scope, work, plan, Now());
        scope.Complete();
        return result;
    }

    private static WorkflowProcessResult DeferUnstarted(IScope scope, Work work, Plan plan, DateTime now)
    {
        // A crash before this claim may have spent an earlier attempt. Preserve that history;
        // only the current unstarted claim is reversed under the verified lease/form fence.
        if (plan.Step.FailureCode is not null || plan.Step.AttemptCount < 1 || work.Execution.AttemptCount < 1
            || work.Queue.LeaseExpiresUtc <= now)
            return WorkflowProcessResult.LeaseLost;
        int previousAttempts = plan.Step.AttemptCount - 1;
        WorkflowFailureCode? priorFailure = previousAttempts == 0 ? null : WorkflowFailureCode.Retryable;
        SetStep(scope, plan.Step.Id, WorkflowRunState.Pending, previousAttempts, now, null, priorFailure);
        SetExecution(scope, work.Execution.Id, WorkflowRunState.Pending, work.Execution.AttemptCount - 1, now, null, priorFailure);
        ReleaseQueue(scope, work.Queue.Id, work.Queue.AvailableUtc);
        return WorkflowProcessResult.NoWork;
    }

    private static WorkflowProcessResult FinishOutcome(IScope scope, Work work, Plan plan, WorkflowStepOutcome outcome, DateTime now)
    {
        InqivoWorkflowStepDto step = plan.Step;
        WorkflowProcessResult result;
        switch (outcome)
        {
            case WorkflowStepOutcome.Succeeded:
                SetStep(scope, step.Id, WorkflowRunState.Succeeded, step.AttemptCount, now, now, null);
                SetExecution(scope, work.Execution.Id, plan.IsLast ? WorkflowRunState.Succeeded : WorkflowRunState.Pending,
                    work.Execution.AttemptCount, now, plan.IsLast ? now : null, null);
                if (plan.IsLast)
                {
                    DeleteQueue(scope, work.Queue.Id);
                    result = WorkflowProcessResult.Completed;
                }
                else
                {
                    ReleaseQueue(scope, work.Queue.Id, now);
                    result = WorkflowProcessResult.Advanced;
                }
                break;
            case WorkflowStepOutcome.RetryableFailure when step.AttemptCount < MaxAttemptsPerStep:
                SetStep(scope, step.Id, WorkflowRunState.Pending, step.AttemptCount, now, null, WorkflowFailureCode.Retryable);
                SetExecution(scope, work.Execution.Id, WorkflowRunState.Pending, work.Execution.AttemptCount, now, null, WorkflowFailureCode.Retryable);
                ReleaseQueue(scope, work.Queue.Id, now.AddSeconds(30 * (1 << (step.AttemptCount - 1))));
                result = WorkflowProcessResult.RetryScheduled;
                break;
            default:
                FinishFailed(scope, work, step,
                    outcome == WorkflowStepOutcome.RetryableFailure ? WorkflowFailureCode.AttemptsExhausted : WorkflowFailureCode.Permanent, now);
                result = WorkflowProcessResult.DeadLettered;
                break;
        }
        return result;
    }

    private static bool LockForm(IScope scope, Guid siteRootKey, Guid formId) =>
        scope.Database.Execute($"UPDATE {Forms} SET revision = revision WHERE id = @0 AND siteRootKey = @1", formId, siteRootKey) == 1;

    private static Work? ReadOwnedWork(IScope scope, Guid siteRootKey, WorkflowDueCandidate candidate)
    {
        // Form scope and the immutable submission's publication must agree before touching its ledger.
        InqivoWorkflowExecutionDto? execution = scope.Database.FirstOrDefault<InqivoWorkflowExecutionDto>(new Sql(
            $@"SELECT e.* FROM {Executions} e INNER JOIN {Submissions} s ON s.id = e.submissionId
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE e.id = @0 AND s.formId = @1 AND s.siteRootKey = @2", candidate.ExecutionId, candidate.FormId, siteRootKey));
        if (execution is null)
            return null;
        InqivoWorkflowOutboxDto? queue = scope.Database.FirstOrDefault<InqivoWorkflowOutboxDto>(new Sql(
            $"SELECT * FROM {Outbox} WHERE id = @0 AND executionId = @1", candidate.QueueId, execution.Id));
        return queue is null ? null : new(queue, execution);
    }

    private bool TryReadPlan(IScope scope, Guid formId, Work work, out Plan? plan)
    {
        plan = null;
        InqivoWorkflowExecutionDto execution = work.Execution;
        bool running = execution.Status == (int)WorkflowRunState.Running;
        if ((!running && execution.Status != (int)WorkflowRunState.Pending) || execution.CompletedUtc is not null
            || execution.AttemptCount < 0 || execution.AttemptCount > WorkflowDefinitionCodec.MaxActions * MaxAttemptsPerStep
            || running != work.Queue.LeaseToken.HasValue || running != work.Queue.LeaseExpiresUtc.HasValue
            || work.Queue.LeaseToken == Guid.Empty
            || (running && execution.FailureCode is not null
                && execution.FailureCode != (int)WorkflowFailureCode.EmailDispatchStarted
                && execution.FailureCode != (int)WorkflowFailureCode.WebhookDispatchStarted))
            return false;

        // Always use the receipt's exact immutable form and workflow snapshots, even after republish/archive.
        InqivoFormVersionDto? publication = scope.Database.FirstOrDefault<InqivoFormVersionDto>(new Sql(
            $@"SELECT v.* FROM {Versions} v INNER JOIN {Submissions} s ON s.formVersionId = v.id AND s.formId = v.formId
WHERE s.id = @0 AND v.formId = @1", execution.SubmissionId, formId));
        if (publication is null || publication.VersionNumber < 1
            || !FormDefinitionCodec.TryRead(publication.SchemaVersion, publication.DefinitionJson, out FormDefinition? form)
            || FormDefinitionValidator.Validate(publication.DisplayName, form, publishing: true).Count != 0)
            return false;
        InqivoWorkflowVersionDto? version = scope.Database.FirstOrDefault<InqivoWorkflowVersionDto>(new Sql(
            $"SELECT * FROM {Workflows} WHERE id = @0 AND formId = @1 AND formVersionId = @2",
            execution.WorkflowVersionId, formId, publication.Id));
        if (version is null || version.VersionNumber < 1 || version.PublishedBy == Guid.Empty
            || !WorkflowDefinitionCodec.TryRead(version.SchemaVersion, version.DefinitionJson, form!, catalog, out WorkflowDefinition? definition))
            return false;

        Page<InqivoWorkflowStepDto> rows = scope.Database.Page<InqivoWorkflowStepDto>(1, WorkflowDefinitionCodec.MaxActions, new Sql(
            $"SELECT * FROM {Steps} WHERE executionId = @0 ORDER BY stepNumber", execution.Id));
        if (definition!.Actions.Count == 0 || rows.TotalItems != definition.Actions.Count)
            return false;
        int attempts = 0;
        for (int i = 0; i < rows.Items.Count; i++)
        {
            InqivoWorkflowStepDto step = rows.Items[i];
            WorkflowAction action = definition.Actions[i];
            if (step.Id == Guid.Empty || step.StepNumber != i + 1 || step.ActionId != action.Id
                || step.AttemptCount < 0 || step.AttemptCount > MaxAttemptsPerStep)
                return false;
            attempts += step.AttemptCount;
            if (plan is null && step.Status == (int)WorkflowRunState.Succeeded)
            {
                if (step.AttemptCount < 1 || step.CompletedUtc is null || step.FailureCode is not null)
                    return false;
                continue;
            }
            if (step.CompletedUtc is not null)
                return false;
            if (plan is null)
            {
                if (step.Status != (int)(running ? WorkflowRunState.Running : WorkflowRunState.Pending)
                    || (running && (step.AttemptCount < 1 || (step.FailureCode is not null
                        && !IsDispatchMarker(step.FailureCode, action.ProviderAlias))))
                    || (!running && (step.AttemptCount >= MaxAttemptsPerStep
                        || step.FailureCode != (step.AttemptCount == 0 ? null : (int?)WorkflowFailureCode.Retryable)))
                    || execution.FailureCode != step.FailureCode)
                    return false;
                plan = new(step, action, i == rows.Items.Count - 1, form!, publication.Id);
            }
            else if (step.Status != (int)WorkflowRunState.Pending || step.AttemptCount != 0 || step.FailureCode is not null)
                return false;
        }
        return plan is not null && attempts == execution.AttemptCount;
    }

    private static bool IsDispatchMarker(int? code, string alias) =>
        code == (int)WorkflowFailureCode.EmailDispatchStarted && WorkflowEmailPolicy.IsEmailAction(alias)
        || code == (int)WorkflowFailureCode.WebhookDispatchStarted && alias == WorkflowWebhookPolicy.Alias;

    private static void FinishFailed(IScope scope, Work work, InqivoWorkflowStepDto step, WorkflowFailureCode code, DateTime now)
    {
        SetStep(scope, step.Id, WorkflowRunState.DeadLettered, step.AttemptCount, now, now, code);
        SetExecution(scope, work.Execution.Id, WorkflowRunState.DeadLettered, work.Execution.AttemptCount, now, now, code);
        DeleteQueue(scope, work.Queue.Id);
    }

    private static void DeadLetterInvalid(IScope scope, Work work, DateTime now)
    {
        // Only a verified owned execution is eligible. Preserve malformed checkpoints for diagnosis;
        // if an unexpected queue exists for a terminal ledger, remove it without rewriting history.
        if (work.Execution.Status != (int)WorkflowRunState.Succeeded && work.Execution.Status != (int)WorkflowRunState.DeadLettered)
            SetExecution(scope, work.Execution.Id, WorkflowRunState.DeadLettered, work.Execution.AttemptCount, now, now, WorkflowFailureCode.InvalidStoredDefinition);
        DeleteQueue(scope, work.Queue.Id);
    }

    private static void SetStep(IScope scope, Guid id, WorkflowRunState state, int attempts, DateTime now, DateTime? completed, WorkflowFailureCode? code) =>
        RequireOne(scope.Database.Execute($"UPDATE {Steps} SET status = @0, attemptCount = @1, updatedUtc = @2, completedUtc = @3, failureCode = @4 WHERE id = @5",
            (int)state, attempts, now, (object?)completed ?? DBNull.Value, (object?)(int?)code ?? DBNull.Value, id));

    private static void SetExecution(IScope scope, Guid id, WorkflowRunState state, int attempts, DateTime now, DateTime? completed, WorkflowFailureCode? code) =>
        RequireOne(scope.Database.Execute($"UPDATE {Executions} SET status = @0, attemptCount = @1, updatedUtc = @2, completedUtc = @3, failureCode = @4 WHERE id = @5",
            (int)state, attempts, now, (object?)completed ?? DBNull.Value, (object?)(int?)code ?? DBNull.Value, id));

    private static void ReleaseQueue(IScope scope, Guid id, DateTime available) =>
        RequireOne(scope.Database.Execute($"UPDATE {Outbox} SET availableUtc = @0, leaseToken = NULL, leaseExpiresUtc = NULL WHERE id = @1", available, id));

    private static void DeleteQueue(IScope scope, Guid id) =>
        RequireOne(scope.Database.Execute($"DELETE FROM {Outbox} WHERE id = @0", id));

    private static void RequireOne(int affected)
    {
        if (affected != 1)
            throw new InvalidOperationException("Workflow ledger changed inside the form fence.");
    }

    private DateTime Now()
    {
        DateTime utc = clock.GetUtcNow().UtcDateTime;
        return new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }
}

internal sealed class WorkflowDueCandidate
{
    public Guid QueueId { get; set; }
    public Guid ExecutionId { get; set; }
    public Guid FormId { get; set; }
}
