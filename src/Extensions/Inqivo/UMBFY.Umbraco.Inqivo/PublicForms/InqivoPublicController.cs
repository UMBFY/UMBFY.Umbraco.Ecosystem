using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Logging;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Web.Common.Filters;
using Umbraco.Cms.Web.Website.Controllers;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

/// <summary>Native same-page form POST; there is no anonymous submission-read API.</summary>
[AllowAnonymous]
public sealed class InqivoPublicController(
    IUmbracoContextAccessor contexts, IUmbracoDatabaseFactory databaseFactory, ServiceContext services,
    AppCaches caches, IProfilingLogger logger, IPublishedUrlProvider urls)
    : SurfaceController(contexts, databaseFactory, services, caches, logger, urls)
{
    [HttpPost]
    [ValidateUmbracoFormRouteString]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(PublicFormTransport.MaxBodyBytes)]
    public async Task<IActionResult> Submit()
    {
        PublicFormView.NoStore(Response);
        var requestServices = HttpContext.RequestServices;
        // Never trust forwarding headers directly; only the host's configured proxy middleware may resolve a source.
        if (!requestServices.GetRequiredService<PublicFormRateGate>().TryAcquire(HttpContext.Connection.RemoteIpAddress))
        {
            Response.Headers.RetryAfter = "60";
            return StatusCode(StatusCodes.Status429TooManyRequests);
        }

        PublicPage? page = requestServices.GetRequiredService<PublicPageResolver>().Resolve(HttpContext);
        if (page is null)
            return NotFound();
        if (!PublicFormTransport.IsAllowed(Request, page))
            return BadRequest();

        IFormCollection posted;
        try
        {
            posted = await Request.ReadFormAsync(HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException)
        {
            return BadRequest();
        }
        string antiforgeryField = requestServices.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.FormFieldName;
        PublicFormPost? post = PublicFormTransport.Parse(posted, antiforgeryField);
        if (post is null)
            return BadRequest();
        PublicFormContext? context = requestServices.GetRequiredService<PublicFormTokens>().Read(post.Token, page);
        if (context is null)
            return BadRequest();

        // Retain the exact publication for the success message if a concurrent publisher changes it after acceptance.
        PublicFormPublication? publication = requestServices.GetRequiredService<IPublicFormReader>().Read(page.Site, context.FormId);
        if (publication is null)
            return NotFound();
        if (publication.VersionId != context.VersionId)
            return StatusCode(StatusCodes.Status409Conflict);

        SubmissionResult result = requestServices.GetRequiredService<ISubmissionStore>().Accept(
            page.Site, new(context.FormId, context.VersionId, context.IdempotencyKey, post.Fields));

        if (result.Status is SubmissionStatus.Accepted or SubmissionStatus.AlreadyAccepted)
        {
            HttpContext.Items[PublicFormFeedback.ItemKey] = new PublicFormFeedback(context, publication, post.Token, true, [], []);
            return CurrentUmbracoPage();
        }

        if (result.Status == SubmissionStatus.Invalid)
        {
            HttpContext.Items[PublicFormFeedback.ItemKey] =
                new PublicFormFeedback(context, publication, post.Token, false, result.Issues ?? [], post.Fields);
            return CurrentUmbracoPage();
        }

        // Never reveal whether a foreign or unavailable form exists; never echo submitted values.
        return result.Status is SubmissionStatus.StaleVersion or SubmissionStatus.IdempotencyConflict
            ? StatusCode(StatusCodes.Status409Conflict) : NotFound();
    }
}
