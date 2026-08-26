using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Realtime;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.IntegrationTests;

public sealed class CollaborationHubIntegrationTests
{
    private static readonly Guid AuthenticatedUserKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public async Task Anonymous_Connection_IsRejected()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: false);
        HubConnection connection = host.CreateClientConnection(includeAccessToken: false);
        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
        Assert.NotEqual(HubConnectionState.Connected, connection.State);
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Authenticated_Connection_IsAccepted_AndIdentityIsServerDerived()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();
        Assert.Equal(HubConnectionState.Connected, connection.State);

        TransportPingAck ack = await connection.InvokeAsync<TransportPingAck>(
            "Ping",
            new TransportPingRequest
            {
                ClientNonce = "nonce-1",
                ClaimedUserKey = Guid.NewGuid().ToString("D"),
            });

        Assert.Equal(AuthenticatedUserKey.ToString("D"), ack.UserKey);
        Assert.True(ack.IgnoredClaimedUserKey);
        Assert.Equal("nonce-1", ack.ClientNonce);
        Assert.False(string.IsNullOrWhiteSpace(ack.ConnectionId));
    }

    [Fact]
    public async Task Transport_Registration_TracksActiveConnections()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        ICollaborationRealtimeTransport transport = host.Services.GetRequiredService<ICollaborationRealtimeTransport>();
        Assert.Equal(0, transport.ActiveConnectionCount);

        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();
        Assert.True(transport.IsConnected);
        Assert.Equal(1, transport.ActiveConnectionCount);

        await connection.StopAsync();

        // OnDisconnectedAsync is asynchronous relative to StopAsync completion.
        for (int attempt = 0; attempt < 50 && transport.ActiveConnectionCount != 0; attempt++)
        {
            await Task.Delay(20);
        }

        Assert.Equal(0, transport.ActiveConnectionCount);
    }

    private sealed class CollaborationHubTestHost : IAsyncDisposable
    {
        private readonly IHost _host;
        private readonly TestServer _server;

        private CollaborationHubTestHost(IHost host, TestServer server)
        {
            _host = host;
            _server = server;
            Services = host.Services;
        }

        public IServiceProvider Services { get; }

        public static async Task<CollaborationHubTestHost> StartAsync(bool authenticate)
        {
            IHostBuilder builder = new HostBuilder()
                .ConfigureWebHost(webBuilder =>
                {
                    webBuilder.UseTestServer();
                    webBuilder.ConfigureServices(services =>
                    {
                        services.AddLogging();
                        services.AddRouting();
                        services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
                        services.AddAuthentication(options =>
                            {
                                options.DefaultAuthenticateScheme = "Test";
                                options.DefaultChallengeScheme = "Test";
                            })
                            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });

                        services.AddAuthorization(options =>
                        {
                            options.AddPolicy("BackOfficeAccess", policy =>
                            {
                                policy.RequireAuthenticatedUser();
                            });
                        });

                        services.AddSignalR();
                        services.AddSingleton(new TestAuthOptions { Authenticate = authenticate });
                    });

                    webBuilder.Configure(app =>
                    {
                        app.UseRouting();
                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.UseEndpoints(endpoints =>
                        {
                            endpoints.MapHub<CollaborationHub>(CollaborationConstants.HubPath);
                        });
                    });
                });

            IHost host = await builder.StartAsync();
            TestServer server = host.GetTestServer();
            return new CollaborationHubTestHost(host, server);
        }

        public HubConnection CreateClientConnection(bool includeAccessToken)
        {
            return new HubConnectionBuilder()
                .WithUrl(new Uri(_server.BaseAddress!, CollaborationConstants.HubPath.TrimStart('/')), options =>
                {
                    options.HttpMessageHandlerFactory = _ => _server.CreateHandler();
                    if (includeAccessToken)
                    {
                        options.AccessTokenProvider = () => Task.FromResult<string?>("test-token");
                    }
                })
                .Build();
        }

        public async ValueTask DisposeAsync()
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    private sealed class TestAuthOptions
    {
        public bool Authenticate { get; init; }
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly TestAuthOptions _options;

        public TestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            TestAuthOptions testOptions)
            : base(options, logger, encoder)
        {
            _options = testOptions;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!_options.Authenticate)
            {
                return Task.FromResult(AuthenticateResult.Fail("anonymous"));
            }

            ClaimsIdentity identity = new(
                [
                    new Claim("sub", AuthenticatedUserKey.ToString("D")),
                    new Claim(ClaimTypes.GivenName, "Editor"),
                ],
                authenticationType: "Test");

            ClaimsPrincipal principal = new(identity);
            AuthenticationTicket ticket = new(principal, "Test");
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
