using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.PublicForms;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

public sealed partial class InqivoMigrationHostTests
{
    [Fact]
    public async Task WorkflowEngine_MultiProcessClaimsAndAbandonedDispatchesAreFenced()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        CancellationToken ct = timeout.Token;
        if (MultiNodeHost.IsPeer)
        {
            await RunMultiNodePeerAsync(ct);
            return;
        }

        // Distinct site scopes keep the four cases from consuming one another's candidates.
        QueuedWorkflow race = CreateQueuedWorkflow();
        QueuedWorkflow recover = CreateQueuedWorkflow();
        QueuedWorkflow email = CreateEmailWorkflow();
        QueuedWorkflow webhook = CreateWebhookWorkflow();
        DateTime now = new[] { race, recover, email, webhook }.Max(x => x.Receipt.AcceptedUtc).AddSeconds(1);
        var clock = new ManualWorkflowClock(now);
        var raceEngine = NewEngine(race, clock);
        var recoverEngine = NewEngine(recover, clock);
        var emailEngine = NewEngine(email, clock);
        var webhookEngine = NewEngine(webhook, clock);

        var context = new PublicFormContext(
            new(Guid.NewGuid(), race.Access.SiteRootKey, "en-US", "https://example.invalid", "synthetic-target"),
            race.Attempt.FormId, race.Attempt.FormVersionId, Guid.NewGuid(), "multi-node");
        PublicFormTokens tokens = MultiNodeHost.Get<PublicFormTokens>();
        var plan = new PeerPlan(now, race.Access.SiteRootKey, recover.Access.SiteRootKey,
            email.Access.SiteRootKey, webhook.Access.SiteRootKey, context, tokens.Create(context));

        string pipeName = $"umbfy-inqivo-{Guid.NewGuid():N}";
        using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using Process peer = StartMultiNodePeer(pipeName);
        // Do not put peer output, protected contexts, leases or connection strings in test logs.
        Task stdout = peer.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
        Task stderr = peer.StandardError.BaseStream.CopyToAsync(Stream.Null);
        try
        {
            Task connected = pipe.WaitForConnectionAsync(ct);
            Task exited = peer.WaitForExitAsync(ct);
            Assert.True(await Task.WhenAny(connected, exited) == connected,
                "The separate test host exited before connecting.");
            await connected;

            using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
            await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
            await WritePeerAsync(writer, plan, ct);
            PeerReady ready = await ReadPeerAsync<PeerReady>(reader, "startup and shared context validation", ct);
            Assert.NotEqual(Environment.ProcessId, ready.ProcessId);

            // Neither contender may checkpoint until both have reported their first claim.
            await WritePeerAsync(writer, "race", ct);
            WorkflowLease? localClaim = raceEngine.TryClaimDue(plan.RaceRoot);
            PeerClaim remoteClaim = await ReadPeerAsync<PeerClaim>(reader, "competing claim", ct);
            Assert.True((localClaim is not null) != remoteClaim.Claimed, "Exactly one node must obtain the first lease.");
            if (localClaim is not null)
            {
                Assert.Equal(1, localClaim.Attempt);
                Assert.Equal(WorkflowProcessResult.Advanced, raceEngine.ProcessClaim(localClaim, _ => WorkflowStepOutcome.Succeeded));
            }
            await WritePeerAsync(writer, "continue", ct);
            PeerOutcome outcome = await ReadPeerAsync<PeerOutcome>(reader, "reserved dispatches and abandoned lease", ct);
            await exited;
            Assert.Equal(0, peer.ExitCode);

            PublicFormContext? returned = tokens.Read(outcome.ReturnToken, context.Page);
            Assert.True(returned == (context with { IdempotencyKey = outcome.ReturnIdempotencyKey }));
            Assert.Null(tokens.Read(outcome.ReturnToken, context.Page with { SiteRootKey = Guid.NewGuid() }));

            Assert.Equal(1, ReadWorkflowSteps(race.ExecutionId)[0].AttemptCount);
            Assert.Equal((int)WorkflowRunState.Succeeded, ReadWorkflowSteps(race.ExecutionId)[0].Status);
            WorkflowLease next = Assert.IsType<WorkflowLease>(raceEngine.TryClaimDue(plan.RaceRoot));
            Assert.Equal(race.Definition.Actions[1].Id, next.ActionId);
            Assert.Equal(WorkflowProcessResult.Completed, raceEngine.ProcessClaim(next, _ => WorkflowStepOutcome.Succeeded));
            Assert.Equal(new[] { 1, 1 }, ReadWorkflowSteps(race.ExecutionId).Select(step => step.AttemptCount));
            Assert.Null(ReadWorkflowQueue(race.ExecutionId));

            Assert.Equal(1, outcome.Recovery.Attempt);
            Assert.Equal(1, outcome.Email.Attempt);
            Assert.Equal(1, outcome.Webhook.Attempt);
            Assert.Equal((int)WorkflowFailureCode.EmailDispatchStarted, ReadWorkflowExecution(email.ExecutionId).FailureCode);
            Assert.Equal((int)WorkflowFailureCode.WebhookDispatchStarted, ReadWorkflowExecution(webhook.ExecutionId).FailureCode);
            clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds - 1));
            Assert.Null(recoverEngine.TryClaimDue(plan.RecoveryRoot));
            Assert.Null(emailEngine.TryClaimDue(plan.EmailRoot));
            Assert.Null(webhookEngine.TryClaimDue(plan.WebhookRoot));

            clock.Advance(TimeSpan.FromSeconds(2));
            WorkflowLease replacement = Assert.IsType<WorkflowLease>(recoverEngine.TryClaimDue(plan.RecoveryRoot));
            Assert.Equal(outcome.Recovery.StepId, replacement.StepId);
            Assert.True(outcome.Recovery.Token != replacement.Token, "Recovery must use a new fencing token.");
            Assert.Equal(2, replacement.Attempt);
            int callbacks = 0;
            WorkflowStepOutcome Execute(WorkflowStepContext _)
            {
                callbacks++;
                return WorkflowStepOutcome.Succeeded;
            }

            Assert.Equal(WorkflowProcessResult.LeaseLost, recoverEngine.ProcessClaim(outcome.Recovery, Execute));
            Assert.Equal(0, callbacks);
            Assert.Equal(WorkflowProcessResult.Advanced, recoverEngine.ProcessClaim(replacement, Execute));
            Assert.Equal(WorkflowProcessResult.LeaseLost, recoverEngine.ProcessClaim(replacement, Execute));
            Assert.Equal(WorkflowProcessResult.Completed, recoverEngine.ProcessNext(plan.RecoveryRoot, Execute));
            Assert.Equal(2, callbacks);
            Assert.Equal(new[] { 2, 1 }, ReadWorkflowSteps(recover.ExecutionId).Select(step => step.AttemptCount));
            Assert.Null(ReadWorkflowQueue(recover.ExecutionId));

            // A reservation with an unknown outcome is terminal, not a retryable send.
            Assert.Null(emailEngine.TryClaimDue(plan.EmailRoot));
            Assert.Null(webhookEngine.TryClaimDue(plan.WebhookRoot));
            Assert.Equal(WorkflowProcessResult.LeaseLost, emailEngine.CompleteEmail(outcome.Email, delivered: true));
            Assert.Equal(WorkflowProcessResult.LeaseLost, webhookEngine.CompleteWebhook(outcome.Webhook, delivered: true));
            AssertUnknownDispatch(email, WorkflowFailureCode.EmailOutcomeUnknown);
            AssertUnknownDispatch(webhook, WorkflowFailureCode.WebhookOutcomeUnknown);
        }
        finally
        {
            if (!peer.HasExited)
                peer.Kill(entireProcessTree: true);
            await peer.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
            await Task.WhenAll(stdout, stderr).WaitAsync(TimeSpan.FromSeconds(15));
        }
    }

    private void AssertUnknownDispatch(QueuedWorkflow queued, WorkflowFailureCode code)
    {
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)code, execution.FailureCode);
        Assert.Equal(1, execution.AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    private Process StartMultiNodePeer(string pipeName)
    {
        var start = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = MultiNodeHost.Root,
        };
        start.ArgumentList.Add("vstest");
        start.ArgumentList.Add(typeof(InqivoMigrationHostTests).Assembly.Location);
        start.ArgumentList.Add($"/TestCaseFilter:FullyQualifiedName={typeof(InqivoMigrationHostTests).FullName}.{nameof(WorkflowEngine_MultiProcessClaimsAndAbandonedDispatchesAreFenced)}");
        start.ArgumentList.Add("/Logger:console;verbosity=minimal");
        start.Environment[InqivoMigrationHost.PeerRootVariable] = MultiNodeHost.Root;
        start.Environment[InqivoMigrationHost.PeerPipeVariable] = pipeName;
        if (MultiNodeHost.SqlDatabase is string database)
            start.Environment[InqivoMigrationHost.PeerDatabaseVariable] = database;
        else
            start.Environment.Remove(InqivoMigrationHost.PeerDatabaseVariable);

        return Process.Start(start) ?? throw new InvalidOperationException("Could not start a separate Inqivo test host.");
    }

    private async Task RunMultiNodePeerAsync(CancellationToken ct)
    {
        using var pipe = new NamedPipeClientStream(".", MultiNodeHost.PeerPipeName,
            PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(ct);
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };

        PeerPlan plan = await ReadPeerAsync<PeerPlan>(reader, "plan", ct);
        PublicFormTokens tokens = MultiNodeHost.Get<PublicFormTokens>();
        Assert.True(tokens.Read(plan.ContextToken, plan.Context.Page) == plan.Context);
        Assert.Null(tokens.Read(plan.ContextToken, plan.Context.Page with { PageKey = Guid.NewGuid() }));
        await WritePeerAsync(writer, new PeerReady(Environment.ProcessId), ct);

        var clock = new ManualWorkflowClock(plan.ClockUtc);
        var scopes = MultiNodeHost.Get<IScopeProvider>();
        var race = new NPocoWorkflowExecutionEngine(scopes, TestWorkflowCatalog(), clock);
        Assert.Equal("race", await ReadPeerAsync<string>(reader, "race signal", ct));
        WorkflowLease? first = race.TryClaimDue(plan.RaceRoot);
        await WritePeerAsync(writer, new PeerClaim(first is not null), ct);
        Assert.Equal("continue", await ReadPeerAsync<string>(reader, "checkpoint signal", ct));
        if (first is not null)
        {
            Assert.Equal(1, first.Attempt);
            Assert.Equal(WorkflowProcessResult.Advanced, race.ProcessClaim(first, _ => WorkflowStepOutcome.Succeeded));
        }

        WorkflowLease recovery = Assert.IsType<WorkflowLease>(race.TryClaimDue(plan.RecoveryRoot));
        var email = new NPocoWorkflowExecutionEngine(scopes,
            new WorkflowActionCatalog([new ConfirmationEmailWorkflowDescriptor(), new NotificationEmailWorkflowDescriptor()]), clock);
        var webhook = new NPocoWorkflowExecutionEngine(scopes, new WorkflowActionCatalog([new WebhookWorkflowDescriptor()]), clock);
        WorkflowLease emailLease = Assert.IsType<WorkflowLease>(email.TryClaimDue(plan.EmailRoot));
        WorkflowLease webhookLease = Assert.IsType<WorkflowLease>(webhook.TryClaimDue(plan.WebhookRoot));
        var emailConfig = EmailConfiguration(plan.EmailRoot);
        var webhookConfig = WebhookConfiguration(plan.WebhookRoot);
        WorkflowEmailPolicy emailPolicy = Assert.IsType<WorkflowEmailPolicy>(
            WorkflowEmailPolicy.Read(emailConfig, plan.EmailRoot, "forms@example.invalid"));
        WorkflowWebhookPolicy webhookPolicy = Assert.IsType<WorkflowWebhookPolicy>(
            WorkflowWebhookPolicy.Read(webhookConfig, plan.WebhookRoot));
        Assert.True(email.PrepareEmail(emailLease, emailPolicy).Message is not null);
        Assert.Null(email.PrepareEmail(emailLease, emailPolicy).Message);
        Assert.True(webhook.PrepareWebhook(webhookLease, webhookPolicy).Request is not null);
        Assert.Null(webhook.PrepareWebhook(webhookLease, webhookPolicy).Request);

        // No transports are called. Leave these durable reservations and the metadata lease unfinished.
        PublicFormContext returned = plan.Context with { IdempotencyKey = Guid.NewGuid() };
        await WritePeerAsync(writer, new PeerOutcome(recovery, emailLease, webhookLease, returned.IdempotencyKey, tokens.Create(returned)), ct);
    }

    private static Task WritePeerAsync<T>(StreamWriter writer, T value, CancellationToken ct) =>
        writer.WriteLineAsync(JsonSerializer.Serialize(value).AsMemory(), ct);

    private static async Task<T> ReadPeerAsync<T>(StreamReader reader, string stage, CancellationToken ct) where T : class
    {
        string? line = await reader.ReadLineAsync(ct);
        if (line is null)
            throw new InvalidOperationException($"The separate test host stopped before {stage}.");
        try
        {
            return JsonSerializer.Deserialize<T>(line) ?? throw new InvalidOperationException($"Missing peer message at {stage}.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"Invalid peer message at {stage}.");
        }
    }

    private sealed record PeerPlan(DateTime ClockUtc, Guid RaceRoot, Guid RecoveryRoot, Guid EmailRoot, Guid WebhookRoot,
        PublicFormContext Context, string ContextToken)
    {
        public override string ToString() => nameof(PeerPlan);
    }

    private sealed record PeerReady(int ProcessId);
    private sealed record PeerClaim(bool Claimed);
    private sealed record PeerOutcome(WorkflowLease Recovery, WorkflowLease Email, WorkflowLease Webhook,
        Guid ReturnIdempotencyKey, string ReturnToken)
    {
        public override string ToString() => nameof(PeerOutcome);
    }
}
