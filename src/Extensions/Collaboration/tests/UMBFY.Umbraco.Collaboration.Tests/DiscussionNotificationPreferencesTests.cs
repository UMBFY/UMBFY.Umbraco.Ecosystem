using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class DiscussionNotificationPreferencesTests
{
    [Fact]
    public void Preferences_are_scoped_to_authenticated_user_and_require_complete_values()
    {
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        var store = new Store();
        var controller = new DiscussionNotificationPreferencesController(store);
        controller.ControllerContext = Principal(first);
        Assert.Equal(DiscussionNotificationPreferences.Default,
            Assert.IsType<OkObjectResult>(controller.Get()).Value);
        Assert.IsType<BadRequestObjectResult>(controller.Update(new(null, false, false)));
        Assert.Empty(store.Values);
        var muted = new DiscussionNotificationPreferences(false, false, false);
        Assert.Equal(muted, Assert.IsType<OkObjectResult>(controller.Update(new(false, false, false))).Value);
        Assert.Equal(muted, store.Values[first]);
        controller.ControllerContext = Principal(second);
        Assert.Equal(DiscussionNotificationPreferences.Default, Assert.IsType<OkObjectResult>(controller.Get()).Value);
        controller.ControllerContext = Principal(null);
        Assert.IsType<UnauthorizedResult>(controller.Get());
        Assert.IsType<UnauthorizedResult>(controller.Update(new(true, true, true)));
        Assert.Single(store.Values);
    }

    [Fact]
    public void Task_assignments_and_updates_are_mandatory_even_when_optional_notifications_are_muted()
    {
        var muted = new DiscussionNotificationPreferences(false, false, false);
        Assert.False(muted.Allows("mention"));
        Assert.False(muted.Allows("reply"));
        Assert.False(muted.Allows(EditorialTaskReminderRules.DueSoon));
        Assert.False(muted.Allows(EditorialTaskReminderRules.Overdue));
        Assert.True(muted.Allows("assignment"));
        Assert.True(muted.Allows("request-update"));
    }

    private static ControllerContext Principal(Guid? key) => new()
    {
        HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(key.HasValue
                ? new ClaimsIdentity([new Claim("sub", key.Value.ToString("D"))], "Test")
                : new ClaimsIdentity()),
        },
    };

    private sealed class Store : IDiscussionNotificationPreferencesStore
    {
        public Dictionary<Guid, DiscussionNotificationPreferences> Values { get; } = [];
        public DiscussionNotificationPreferences Get(Guid recipient) =>
            Values.TryGetValue(recipient, out var value) ? value : DiscussionNotificationPreferences.Default;
        public void Set(Guid recipient, DiscussionNotificationPreferences preferences) => Values[recipient] = preferences;
    }
}
