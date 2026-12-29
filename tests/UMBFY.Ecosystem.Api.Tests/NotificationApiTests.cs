using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

[Collection(PortalApiTestCollection.Name)]
public sealed class NotificationApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly PortalApiFactory _factory;

    public NotificationApiTests(PortalApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Publish_Dedupe_Skips_Second_Same_Key()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        INotificationPublisher publisher = scope.ServiceProvider.GetRequiredService<INotificationPublisher>();
        string key = $"dedupe-test:{Guid.NewGuid():N}";

        bool first = await publisher.PublishAsync(
            new NotificationPublishRequest(NotificationEventTypes.Welcome, key, UserId: Guid.NewGuid()));
        bool second = await publisher.PublishAsync(
            new NotificationPublishRequest(NotificationEventTypes.Welcome, key, UserId: Guid.NewGuid()));

        Assert.True(first);
        Assert.False(second);

        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        int count = await db.NotificationEvents.CountAsync(x => x.DedupeKey == key);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task Welcome_Published_Once_After_Verify()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;
        string email = $"welcome-{Guid.NewGuid():N}@example.com";

        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email,
                displayName = "Welcome User",
                password = "Password12345!",
                organizationName = "Welcome Org",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        string token = ExtractTokenFromLastEmail(email);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        // Verify again with same (consumed) token should fail, but Welcome must remain single.
        using HttpResponseMessage verifyAgain = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.NotEqual(HttpStatusCode.OK, verifyAgain.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        PortalUser user = await db.PortalUsers.SingleAsync(x => x.Email == email);
        int welcomeCount = await db.NotificationEvents.CountAsync(x =>
            x.EventType == NotificationEventTypes.Welcome && x.UserId == user.Id);
        Assert.Equal(1, welcomeCount);
        Assert.Equal($"Welcome:{user.Id:N}", (await db.NotificationEvents.SingleAsync(x =>
            x.EventType == NotificationEventTypes.Welcome && x.UserId == user.Id)).DedupeKey);
    }

    [Fact]
    public async Task Billing_Hook_Delivery_Publishes_Via_NotificationPublisher()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        IBillingNotificationDeliveryService delivery =
            scope.ServiceProvider.GetRequiredService<IBillingNotificationDeliveryService>();

        Guid orgId = Guid.NewGuid();
        string payloadKey = $"payment-failed:{Guid.NewGuid():N}";
        db.Organizations.Add(new Organization
        {
            Id = orgId,
            Name = "Bill Hook Org",
            Status = OrganizationStatus.Active,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        });
        db.BillingNotificationHooks.Add(new BillingNotificationHook
        {
            Id = Guid.NewGuid(),
            OrganizationId = orgId,
            Kind = BillingNotificationKind.PaymentFailed,
            PayloadKey = payloadKey,
            CreatedUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();

        int delivered = await delivery.DeliverPendingAsync();
        Assert.True(delivered >= 1);

        NotificationEvent? evt = await db.NotificationEvents.SingleOrDefaultAsync(x => x.DedupeKey == payloadKey);
        Assert.NotNull(evt);
        Assert.Equal(NotificationEventTypes.PaymentFailed, evt!.EventType);
        Assert.True(await db.BillingNotificationHooks.AnyAsync(x => x.PayloadKey == payloadKey && x.DeliveredUtc != null));
    }

    [Fact]
    public async Task Preferences_Suppress_PackageUpdates_But_Not_AccountSecurity()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"pref-{Guid.NewGuid():N}@example.com");

        using var authed = Authed(auth.AccessToken);
        using HttpResponseMessage put = await authed.PutAsJsonAsync(
            "/api/portal/v1/me/notification-preferences",
            new[]
            {
                new { category = "PackageUpdates", emailEnabled = false },
                new { category = "AccountSecurity", emailEnabled = false },
            });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await put.Content.ReadAsStringAsync());
        Dictionary<string, JsonElement> byCategory = doc.RootElement.EnumerateArray()
            .ToDictionary(x => x.GetProperty("category").GetString()!, x => x, StringComparer.OrdinalIgnoreCase);
        Assert.False(byCategory["PackageUpdates"].GetProperty("emailEnabled").GetBoolean());
        Assert.True(byCategory["AccountSecurity"].GetProperty("emailEnabled").GetBoolean());
        Assert.True(byCategory["AccountSecurity"].GetProperty("mandatory").GetBoolean());

        using IServiceScope scope = _factory.Services.CreateScope();
        INotificationPublisher publisher = scope.ServiceProvider.GetRequiredService<INotificationPublisher>();
        INotificationDeliveryService delivery = scope.ServiceProvider.GetRequiredService<INotificationDeliveryService>();
        ICommercialOutboxProcessor outbox = scope.ServiceProvider.GetRequiredService<ICommercialOutboxProcessor>();

        string updateKey = $"CriticalUpdate:{Guid.NewGuid():N}";
        await publisher.PublishAsync(new NotificationPublishRequest(
            NotificationEventTypes.CriticalUpdateAvailable,
            updateKey,
            OrganizationId: auth.DefaultOrganizationId,
            UserId: auth.UserId,
            PayloadJson: """{"PackageId":"UMBFY.Test"}"""));

        string securityKey = $"WelcomePref:{auth.UserId:N}:{Guid.NewGuid():N}";
        await publisher.PublishAsync(new NotificationPublishRequest(
            NotificationEventTypes.Welcome,
            securityKey,
            UserId: auth.UserId));

        await outbox.ProcessPendingAsync();

        // Hosted outbox may race; deliver directly if still pending/processing.
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        foreach (NotificationEvent pending in await db.NotificationEvents
                     .Where(x => x.DedupeKey == updateKey || x.DedupeKey == securityKey)
                     .ToListAsync())
        {
            if (pending.Status is NotificationLifecycleStatus.Pending
                or NotificationLifecycleStatus.Processing
                or NotificationLifecycleStatus.Failed)
            {
                try
                {
                    await delivery.DeliverEventAsync(pending.Id);
                }
                catch
                {
                    // delivery asserts below
                }
            }
        }

        db.ChangeTracker.Clear();
        NotificationEvent updateEvt = await db.NotificationEvents.SingleAsync(x => x.DedupeKey == updateKey);
        NotificationEvent welcomeEvt = await db.NotificationEvents.SingleAsync(x => x.DedupeKey == securityKey);
        Assert.Equal(NotificationLifecycleStatus.Suppressed, updateEvt.Status);
        Assert.Equal(NotificationLifecycleStatus.Delivered, welcomeEvt.Status);
    }

    [Fact]
    public async Task Support_InternalNote_Silent_PublicReply_Publishes()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"sup-{Guid.NewGuid():N}@example.com");

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        IAdminInternalNoteService notes = scope.ServiceProvider.GetRequiredService<IAdminInternalNoteService>();
        IAdminSupportOpsService support = scope.ServiceProvider.GetRequiredService<IAdminSupportOpsService>();

        var submission = new SupportSubmission
        {
            Id = Guid.NewGuid(),
            ClientSubmissionId = Guid.NewGuid(),
            OrganizationId = auth.DefaultOrganizationId,
            Title = "Need help",
            Description = "Details",
            Type = SupportSubmissionType.Bug,
            Status = SupportSubmissionStatus.Received,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        db.SupportSubmissions.Add(submission);
        await db.SaveChangesAsync();

        int before = await db.NotificationEvents.CountAsync();
        await notes.AddAsync(
            Guid.NewGuid(),
            "ops@umbfy.test",
            "Support",
            submission.Id.ToString("D"),
            "Internal only — must not notify");
        int afterNote = await db.NotificationEvents.CountAsync();
        Assert.Equal(before, afterNote);

        SupportPublicReplyDto reply = await support.AddPublicReplyAsync(
            Guid.NewGuid(),
            "ops@umbfy.test",
            submission.Id,
            "Customer-visible reply");
        Assert.NotEqual(Guid.Empty, reply.Id);

        Assert.True(await db.NotificationEvents.AnyAsync(x =>
            x.EventType == NotificationEventTypes.SupportReplyAdded
            && x.RelatedEntityId == submission.Id.ToString("D")));
        Assert.True(await db.SupportPublicReplies.AnyAsync(x => x.SupportSubmissionId == submission.Id));
    }

    [Fact]
    public async Task Outbox_DeliverNotification_Succeeds_With_Development_Email()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        INotificationPublisher publisher = scope.ServiceProvider.GetRequiredService<INotificationPublisher>();
        ICommercialOutboxProcessor outbox = scope.ServiceProvider.GetRequiredService<ICommercialOutboxProcessor>();

        Guid userId = Guid.NewGuid();
        string email = $"outbox-{Guid.NewGuid():N}@example.com";
        db.PortalUsers.Add(new PortalUser
        {
            Id = userId,
            Email = email,
            DisplayName = "Outbox User",
            PasswordHash = "x",
            PasswordSalt = "y",
            SecurityStamp = PortalUser.CreateSecurityStamp(),
            Status = PortalUserStatus.Active,
            EmailVerifiedUtc = DateTimeOffset.UtcNow,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();

        DevelopmentEmailSender.LastMessage = null;
        string key = $"OutboxWelcome:{userId:N}";
        Assert.True(await publisher.PublishAsync(new NotificationPublishRequest(
            NotificationEventTypes.Welcome,
            key,
            UserId: userId)));

        Assert.True(await db.CommercialOutboxMessages.AnyAsync(x =>
            x.Type == "DeliverNotification" && x.AggregateId == db.NotificationEvents.Single(e => e.DedupeKey == key).Id));

        await outbox.ProcessPendingAsync();

        NotificationEvent evt = await db.NotificationEvents.SingleAsync(x => x.DedupeKey == key);
        if (evt.Status is NotificationLifecycleStatus.Pending
            or NotificationLifecycleStatus.Processing
            or NotificationLifecycleStatus.Failed)
        {
            INotificationDeliveryService delivery =
                scope.ServiceProvider.GetRequiredService<INotificationDeliveryService>();
            await delivery.DeliverEventAsync(evt.Id);
            db.ChangeTracker.Clear();
            evt = await db.NotificationEvents.SingleAsync(x => x.DedupeKey == key);
        }

        Assert.Equal(NotificationLifecycleStatus.Delivered, evt.Status);
        EmailMessage? delivered = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(delivered);
        Assert.Equal(email, delivered.To);
        Assert.False(string.IsNullOrWhiteSpace(delivered.HtmlBody));
    }

    [Fact]
    public async Task Onboarding_Checklist_Progression()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"onb-{Guid.NewGuid():N}@example.com");
        using var authed = Authed(auth.AccessToken);

        using HttpResponseMessage dash = await authed.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId:D}/dashboard");
        Assert.Equal(HttpStatusCode.OK, dash.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await dash.Content.ReadAsStringAsync());
        JsonElement onboarding = doc.RootElement.GetProperty("onboarding");
        Assert.True(onboarding.GetProperty("emailVerified").GetBoolean());
        Assert.True(onboarding.GetProperty("organizationExists").GetBoolean());
        Assert.False(onboarding.GetProperty("hasRegisteredInstallation").GetBoolean());
        Assert.False(onboarding.GetProperty("isComplete").GetBoolean());
        Assert.True(onboarding.GetProperty("completedCount").GetInt32() >= 2);

        using HttpResponseMessage meOnboarding = await authed.GetAsync("/api/portal/v1/me/onboarding");
        Assert.Equal(HttpStatusCode.OK, meOnboarding.StatusCode);
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(HttpClient client, string email)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email,
                displayName = "Notify User",
                password = "Password12345!",
                organizationName = "Notify Org",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string token = ExtractTokenFromLastEmail(email);
        await client.PostAsJsonAsync("/api/portal/v1/auth/verify-email", new { email, token });
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth!;
    }

    private HttpClient Authed(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static string ExtractTokenFromLastEmail(string email)
    {
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        var match = System.Text.RegularExpressions.Regex.Match(
            message!.PlainTextBody,
            @"token=([^&\s]+)");
        Assert.True(match.Success);
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private sealed class AuthDto
    {
        public Guid UserId { get; set; }
        public string AccessToken { get; set; } = string.Empty;
        public Guid DefaultOrganizationId { get; set; }
    }
}
