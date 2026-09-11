using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using Xunit;

namespace UMBFY.Umbraco.Hub.Ecosystem.Tests;

public sealed class HttpUmbfyEcosystemClientClassificationTests
{
    [Fact]
    public void IsEnabled_Requires_Https_And_Flag()
    {
        Assert.False(HttpUmbfyEcosystemClient.IsEnabled(new UmbfyEcosystemOptions
        {
            Enabled = false,
            BaseUrl = "https://ecosystem.umbfy.test",
        }));
        Assert.False(HttpUmbfyEcosystemClient.IsEnabled(new UmbfyEcosystemOptions
        {
            Enabled = true,
            BaseUrl = "http://ecosystem.umbfy.test",
        }));
        Assert.True(HttpUmbfyEcosystemClient.IsEnabled(new UmbfyEcosystemOptions
        {
            Enabled = true,
            BaseUrl = "https://ecosystem.umbfy.test",
        }));
    }

    [Fact]
    public async Task LocalClient_Never_Leaves_LocalOnly()
    {
        var client = new LocalUmbfyEcosystemClient();
        UmbfySubmissionResult feedback = await client.SubmitFeedbackAsync(new UmbfyFeedbackSubmission
        {
            Id = Guid.NewGuid(),
            Type = UmbfyFeedbackType.Bug,
            Title = "t",
            Description = "d",
            Status = UmbfyFeedbackStatus.SubmittedLocally,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
            LocalUserKey = "u",
        });

        Assert.Equal(UmbfySubmissionMode.LocalOnly, feedback.Mode);
        Assert.False(feedback.IsPermanentFailure);
    }

    [Fact]
    public async Task HttpClient_Classifies_401_As_Permanent()
    {
        using var handler = new StubHandler(System.Net.HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://ecosystem.test/") };
        var client = new HttpUmbfyEcosystemClient(
            http,
            Options.Create(new UmbfyEcosystemOptions
            {
                Enabled = true,
                BaseUrl = "https://ecosystem.test",
                InstallationId = Guid.NewGuid(),
                InstallationKey = Guid.NewGuid(),
                Credential = "secret",
            }),
            NullLogger<HttpUmbfyEcosystemClient>.Instance);

        UmbfySubmissionResult result = await client.HeartbeatAsync(new UmbfyInstallationHeartbeatRequest
        {
            HubVersion = "0.1.0",
        });

        Assert.Equal(UmbfySubmissionMode.RemoteUnavailable, result.Mode);
        Assert.True(result.IsPermanentFailure);
    }

    [Fact]
    public async Task HttpClient_Classifies_503_As_Transient()
    {
        using var handler = new StubHandler(System.Net.HttpStatusCode.ServiceUnavailable);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://ecosystem.test/") };
        var client = new HttpUmbfyEcosystemClient(
            http,
            Options.Create(new UmbfyEcosystemOptions
            {
                Enabled = true,
                BaseUrl = "https://ecosystem.test",
                InstallationId = Guid.NewGuid(),
                InstallationKey = Guid.NewGuid(),
                Credential = "secret",
            }),
            NullLogger<HttpUmbfyEcosystemClient>.Instance);

        UmbfySubmissionResult result = await client.HeartbeatAsync(new UmbfyInstallationHeartbeatRequest
        {
            HubVersion = "0.1.0",
        });

        Assert.Equal(UmbfySubmissionMode.RemoteUnavailable, result.Mode);
        Assert.False(result.IsPermanentFailure);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly System.Net.HttpStatusCode _status;

        public StubHandler(System.Net.HttpStatusCode status) => _status = status;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(_status));
    }
}
