using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using UMBFY.Umbraco.ContentStudio.Jobs;

namespace UMBFY.Umbraco.ContentStudio.Licensing;

/// <summary>What this website may use, for the backoffice.</summary>
public sealed record ContentStudioPlanView
{
    /// <summary>One of <see cref="ContentStudioPlanStates"/>.</summary>
    public required string State { get; init; }
    public string? PlanName { get; init; }

    /// <summary>Why nothing can be started, or null.</summary>
    public string? Message { get; init; }
    public required IReadOnlyList<string> Features { get; init; }

    /// <summary>Null when the plan does not limit new and translated pages.</summary>
    public ContentStudioPageAllowance? Pages { get; init; }

    /// <summary>True when the plan limits pages, but the portal could not say how many are left.</summary>
    public bool PagesUnknown { get; init; }

    /// <summary>Null when any number of AI connections can be used.</summary>
    public int? Connections { get; init; }

    /// <summary>Where the plan can be changed.</summary>
    public string? ManageUrl { get; init; }
}

public sealed record ContentStudioPageAllowance(int Limit, int Used, int Left);

public static class ContentStudioPlanStates
{
    /// <summary>A local test site. Everything works and nothing is counted.</summary>
    public const string Development = "development";
    public const string Active = "active";

    /// <summary>No usable plan. Reading, reviewing, applying and undoing still work.</summary>
    public const string None = "none";
}

/// <summary>The plan does not allow this. The message says why and what to do.</summary>
public sealed class ContentStudioPlanException(string message) : GenerationJobServiceException(message);

/// <summary>Answers a <see cref="ContentStudioPlanException"/> with its message, so that every form can show it.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ContentStudioPlanErrorsAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is not ContentStudioPlanException refused)
            return;
        context.Result = new BadRequestObjectResult(refused.Message);
        context.ExceptionHandled = true;
    }
}

/// <summary>Refuses the action when the plan does not include the feature.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresContentStudioFeatureAttribute(string feature) : Attribute, IAsyncActionFilter
{
    public string Feature { get; } = feature;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        await context.HttpContext.RequestServices.GetRequiredService<IContentStudioPlan>()
            .EnsureAsync(Feature, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        await next().ConfigureAwait(false);
    }
}
