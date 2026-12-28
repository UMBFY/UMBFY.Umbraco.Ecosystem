using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Personal in-app delivery preferences. Assignment and task updates always remain enabled.</summary>
public sealed record DiscussionNotificationPreferences(bool Mentions, bool Replies, bool TaskReminders)
{
    public static DiscussionNotificationPreferences Default { get; } = new(true, true, true);

    public bool Allows(string eventType) => eventType switch
    {
        "mention" => Mentions,
        "reply" => Replies,
        EditorialTaskReminderRules.DueSoon or EditorialTaskReminderRules.Overdue => TaskReminders,
        _ => true,
    };
}

public sealed record DiscussionNotificationPreferencesChange(bool? Mentions, bool? Replies, bool? TaskReminders);

public interface IDiscussionNotificationPreferencesStore
{
    DiscussionNotificationPreferences Get(Guid recipient);
    void Set(Guid recipient, DiscussionNotificationPreferences preferences);
}

[ApiController]
[Authorize(Policy = "BackOfficeAccess")]
[Route("umbraco/management/api/v1/umbfy/collaboration/inbox/preferences")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DiscussionNotificationPreferencesController(IDiscussionNotificationPreferencesStore store) : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Recipient() is Guid recipient ? Ok(store.Get(recipient)) : Unauthorized();

    [HttpPut]
    public IActionResult Update([FromBody] DiscussionNotificationPreferencesChange request)
    {
        if (Recipient() is not Guid recipient) return Unauthorized();
        if (request.Mentions is not bool mentions || request.Replies is not bool replies || request.TaskReminders is not bool reminders)
            return BadRequest("All notification preferences are required.");
        var preferences = new DiscussionNotificationPreferences(mentions, replies, reminders);
        store.Set(recipient, preferences);
        return Ok(preferences);
    }

    private Guid? Recipient() =>
        User.Identity is { IsAuthenticated: true } identity && identity.GetUserKey() is Guid key && key != Guid.Empty
            ? key : null;
}
