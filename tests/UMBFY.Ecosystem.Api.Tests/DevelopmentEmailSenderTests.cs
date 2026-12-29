using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// The sender's hooks are static and the portal tests read them, so this runs in the same serial collection.
/// </summary>
[Collection(PortalApiTestCollection.Name)]
public sealed class DevelopmentEmailSenderTests
{
    [Fact]
    public async Task Last_Message_To_A_Recipient_Survives_Later_Mail_To_Others()
    {
        var sender = new DevelopmentEmailSender(NullLogger<DevelopmentEmailSender>.Instance);
        DevelopmentEmailSender.LastMessage = null;

        await sender.SendAsync(Message("New.User@Example.com", "token=abc"));
        // Background work (the commercial outbox) sends mail to someone else in between.
        await sender.SendAsync(Message("billing@example.com", "Your receipt"));

        Assert.Equal("billing@example.com", DevelopmentEmailSender.LastMessage?.To);
        Assert.Equal("token=abc", DevelopmentEmailSender.LastMessageTo("new.user@example.com")?.PlainTextBody);
        Assert.Equal("token=abc", DevelopmentEmailSender.LastMessageTo(" New.User@Example.com ")?.PlainTextBody);
        Assert.Null(DevelopmentEmailSender.LastMessageTo("nobody@example.com"));
    }

    [Fact]
    public async Task Resetting_Last_Message_Forgets_Every_Recipient()
    {
        var sender = new DevelopmentEmailSender(NullLogger<DevelopmentEmailSender>.Instance);
        await sender.SendAsync(Message("reset@example.com", "token=old"));

        DevelopmentEmailSender.LastMessage = null;

        Assert.Null(DevelopmentEmailSender.LastMessage);
        Assert.Null(DevelopmentEmailSender.LastMessageTo("reset@example.com"));
    }

    private static EmailMessage Message(string to, string body) =>
        new() { To = to, Subject = "Test", PlainTextBody = body };
}
