using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Diagnostics;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

/// <summary>"Also send this report to UMBFY" from websites that are not connected.</summary>
public sealed class HubPublicReportTests
{
    private static UmbfyFeedbackSubmitRequest Report(bool send, string? email = null) => new()
    {
        Type = UmbfyFeedbackType.Bug,
        PackageId = HubConstants.PackageId,
        Title = "Dashboard shows an error",
        Description = "The UMBFY dashboard shows an error after login.",
        StepsToReproduce = "Log in and open UMBFY.",
        Severity = UmbfyFeedbackSeverity.High,
        SendToUmbfy = send,
        ContactEmail = email,
        LocalUserKey = "user-1",
    };

    [Fact]
    public async Task Ticked_SendsOnce_WithReplyAddress_AndMarksSent()
    {
        RecordingClient client = new() { Result = UmbfySubmissionResult.RemoteSubmitted("3f2b1c6e-0000-0000-0000-000000000001") };
        (UmbfyFeedbackService service, IUmbfyFeedbackStore store) = Create(client);

        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(Report(send: true, email: "editor@example.com"));

        Assert.True(result.IsValid);
        Assert.Equal(1, client.Calls);
        Assert.Equal("editor@example.com", client.LastEmail);
        Assert.Equal(UmbfyFeedbackStatus.Sent, result.Submission!.Status);
        UmbfyFeedbackSubmission? stored = await store.GetByIdAsync(result.Submission.Id);
        Assert.Equal(UmbfyFeedbackStatus.Sent, stored!.Status);
        Assert.DoesNotContain("editor@example.com", JsonSerializer.Serialize(stored));
    }

    [Fact]
    public async Task NotTicked_SendsNothing()
    {
        RecordingClient client = new();
        (UmbfyFeedbackService service, _) = Create(client);

        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(Report(send: false));

        Assert.Equal(0, client.Calls);
        Assert.Equal(UmbfyFeedbackStatus.SubmittedLocally, result.Submission!.Status);
    }

    [Fact]
    public async Task Failure_KeepsTheReportHere_WithTheReason_AndDoesNotRetry()
    {
        RecordingClient client = new() { Result = UmbfySubmissionResult.RemoteUnavailable("UMBFY is not reachable right now.") };
        (UmbfyFeedbackService service, IUmbfyFeedbackStore store) = Create(client);

        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(Report(send: true));

        Assert.True(result.IsValid);
        UmbfyFeedbackSubmission? stored = await store.GetByIdAsync(result.Submission!.Id);
        Assert.Equal(UmbfyFeedbackStatus.SubmittedLocally, stored!.Status);
        Assert.Equal("UMBFY is not reachable right now.", stored.LastSyncError);
        Assert.Null(stored.NextRetryUtc);
    }

    [Fact]
    public async Task InvalidReplyAddress_IsRejected_BeforeAnythingIsSavedOrSent()
    {
        RecordingClient client = new();
        (UmbfyFeedbackService service, IUmbfyFeedbackStore store) = Create(client);

        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(Report(send: true, email: "Editor <editor@example.com>"));

        Assert.False(result.IsValid);
        Assert.Equal(0, client.Calls);
        Assert.Empty(await store.ListAsync(0, 10, null, null, null));
    }

    [Fact]
    public async Task ConnectedSite_NeverUsesThePublicRoute()
    {
        RecordingClient client = new();
        UmbfyEcosystemOptions connected = new() { Enabled = true, BaseUrl = "https://api.umbfy.test/", InstallationKey = Guid.NewGuid(), Credential = "c" };
        (UmbfyFeedbackService service, _) = Create(client, connected);

        Assert.False(service.CanSendPublicReport);
        await service.SubmitAsync(Report(send: true));
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public async Task SiteThatCouldConnectButHasNot_KeepsReportsLocal_AndOffersThePublicRoute()
    {
        RecordingClient client = new();
        (UmbfyFeedbackService service, _) = Create(client, new UmbfyEcosystemOptions { Enabled = true, BaseUrl = "https://api.umbfy.test/" });

        Assert.True(service.CanSendPublicReport);
        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(Report(send: false));
        Assert.Equal(UmbfyFeedbackStatus.SubmittedLocally, result.Submission!.Status);
        Assert.Equal(0, client.Calls);
    }

    [Fact]
    public void Option_IsOffered_OnlyWhenTheClientIsAvailable()
    {
        Assert.True(Create(new RecordingClient()).Service.CanSendPublicReport);
        Assert.False(Create(new RecordingClient { Available = false }).Service.CanSendPublicReport);
    }

    [Theory]
    [InlineData(true, "https://api.umbfy.com/", "https://api.umbfy.com/api/v1/public/support-reports")]
    [InlineData(true, "https://api.example.test/base", "https://api.example.test/base/api/v1/public/support-reports")]
    [InlineData(true, "http://api.umbfy.com/", null)]
    [InlineData(true, "https://user:pw@api.umbfy.com/", null)]
    [InlineData(false, "https://api.umbfy.com/", null)]
    public void Endpoint_IsHttpsAndCanBeTurnedOff(bool enabled, string url, string? expected) =>
        Assert.Equal(expected, UmbfyPublicReportClient.EndpointUri(new UmbfyHubPublicReportOptions { Enabled = enabled, Endpoint = url })?.ToString());

    [Fact]
    public void Body_SendsDiagnosticsOnlyWhenIncluded_AndNoSiteAddress()
    {
        UmbfyFeedbackSubmission submission = new()
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.Bug,
            Title = "t",
            Description = "d",
            StepsToReproduce = "s",
            CreatedUtc = DateTimeOffset.UtcNow,
            Status = UmbfyFeedbackStatus.SubmittedLocally,
            IncludeDiagnostics = false,
            DiagnosticsSnapshotJson = "{\"secret\":1}",
            Environment = new UmbfyFeedbackEnvironmentMetadata { UmbracoVersion = "18.0.1", HubVersion = "1.0.0", InstalledPackages = ["UMBFY.Umbraco.Hub@1.0.0"] },
            Attachments = [],
        };

        string json = JsonSerializer.Serialize(UmbfyPublicReportClient.BuildBody(submission, "  editor@example.com "));
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        Assert.Equal("Bug", root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("diagnosticsIncluded").GetBoolean());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("diagnosticsJson").ValueKind);
        Assert.Equal("editor@example.com", root.GetProperty("contactEmail").GetString());
        Assert.Contains("Steps: s", root.GetProperty("description").GetString());
        Assert.Equal("18.0.1", root.GetProperty("umbracoVersion").GetString());
        Assert.False(root.TryGetProperty("domain", out _));
        Assert.False(root.TryGetProperty("credential", out _));
    }

    private static (UmbfyFeedbackService Service, IUmbfyFeedbackStore Store) Create(RecordingClient client, UmbfyEcosystemOptions? ecosystem = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-hub-public-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry([new HubUmbfyPackage()]);
        JsonFileUmbfyFeedbackStore store = new(Path.Combine(root, "feedback.json"));
        UmbfyDiagnosticsAggregator diagnostics = new(
            [new UmbfyHubDiagnosticsProvider(registry, umbracoVersion: null)],
            registry,
            NullLogger<UmbfyDiagnosticsAggregator>.Instance);
        UmbfyFeedbackService service = new(
            store,
            registry,
            diagnostics,
            new LocalUmbfyEcosystemClient(),
            Options.Create(ecosystem ?? new UmbfyEcosystemOptions()),
            NullLogger<UmbfyFeedbackService>.Instance,
            new EmptyServices(),
            client);
        return (service, store);
    }

    private sealed class RecordingClient : IUmbfyPublicReportClient
    {
        public bool Available { get; init; } = true;

        public UmbfySubmissionResult Result { get; init; } = UmbfySubmissionResult.RemoteSubmitted(null);

        public int Calls { get; private set; }

        public string? LastEmail { get; private set; }

        public bool IsAvailable => Available;

        public Task<UmbfySubmissionResult> SendAsync(UmbfyFeedbackSubmission submission, string? contactEmail, CancellationToken cancellationToken = default)
        {
            Calls++;
            LastEmail = contactEmail;
            return Task.FromResult(Result);
        }
    }

    private sealed class EmptyServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
