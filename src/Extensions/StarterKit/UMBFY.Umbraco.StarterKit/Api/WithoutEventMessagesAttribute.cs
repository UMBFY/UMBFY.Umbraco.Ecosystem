using Microsoft.AspNetCore.Mvc.Filters;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// Leaves out the header in which Umbraco repeats every event message of a request. Creating a website publishes dozens
/// of items, one message each, and a proxy with its usual 4 or 8 KB for headers (nginx) then answers with an error page
/// although the website was created. The response has the warnings that matter.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class WithoutEventMessagesAttribute : ActionFilterAttribute
{
    public const string Header = "Umb-Notifications";

    // Umbraco's filter writes the header after the action; a filter with a lower order comes after it.
    public WithoutEventMessagesAttribute() => Order = -1000;

    public override void OnActionExecuted(ActionExecutedContext context) =>
        context.HttpContext.Response.Headers.Remove(Header);
}
