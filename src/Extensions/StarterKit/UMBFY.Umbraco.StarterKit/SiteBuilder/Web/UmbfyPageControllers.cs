using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Web.Common.Controllers;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Web;

/// <summary>Packaged view paths for Site Builder pages.</summary>
public static class UmbfyViews
{
    public const string Page = "~/Views/Umbfy/Page.cshtml";
    public const string Article = "~/Views/Umbfy/Article.cshtml";
    public const string Layout = "~/Views/Umbfy/Layout.cshtml";
}

/// <summary>
/// Renders UMBFY pages without requiring Umbraco template records (route hijacking by
/// document type alias). If a site assigns its own template to the document type, that
/// template wins — so agencies can take over page markup at any time.
/// </summary>
public abstract class UmbfyPageControllerBase : RenderController
{
    private readonly ICompositeViewEngine _viewEngine;

    protected UmbfyPageControllerBase(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
        _viewEngine = compositeViewEngine;
    }

    /// <summary>Packaged view used when the site has not assigned its own template.</summary>
    protected virtual string PackagedView => UmbfyViews.Page;

    /// <summary>The licensed module this page type needs (0.99); without it the page is not shown to visitors.</summary>
    protected virtual string? RequiredFeature => null;

    /// <summary>
    /// Runs before the page renders: sends visitors to the site's primary domain (Site Settings ›
    /// Domains) and keeps test/staging hosts out of search engines.
    /// </summary>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (CurrentPage is { } page)
        {
            IUmbfySiteSettingsService settingsService = HttpContext.RequestServices.GetRequiredService<IUmbfySiteSettingsService>();
            UmbfySiteSettings settings = await settingsService.ForPageAsync(page).ConfigureAwait(false);
            string host = Request.Host.Host;
            bool staging = settingsService.IsStagingHost(settings, host);
            string? redirect = settings.Domains.RedirectTarget(
                Request,
                onSiteDomain: settings.Domains.SiteHosts.Contains(host, StringComparer.OrdinalIgnoreCase),
                isStaging: staging,
                isPreview: UmbracoContext.InPreviewMode);
            if (redirect is not null)
            {
                context.Result = RedirectPermanent(redirect);
                return;
            }

            if (staging)
            {
                Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            }

            if (RequiredFeature is { } feature &&
                HttpContext.RequestServices.GetService<Licensing.IUmbfyRequestEntitlements>() is { } entitlements &&
                !entitlements.Current.Has(feature))
            {
                context.Result = await NotFoundAsync(settings).ConfigureAwait(false);
                return;
            }
        }

        await base.OnActionExecutionAsync(context, next).ConfigureAwait(false);
    }

    /// <summary>The site's own 404 page (Site Settings › Not Found Page) with status 404, or a plain 404.</summary>
    private async Task<IActionResult> NotFoundAsync(UmbfySiteSettings settings)
    {
        if (settings.NotFoundPage is not { } notFound)
        {
            return NotFound();
        }

        // The page renders as the 404 page, not as the hidden page: its site context is built for it up front.
        HttpContext.Items[UmbfyHtmlHelperExtensions.SiteContextKey] = await HttpContext.RequestServices
            .GetRequiredService<Site.IUmbfySiteContextFactory>()
            .CreateAsync(notFound, UmbracoContext.InPreviewMode, HttpContext.RequestAborted)
            .ConfigureAwait(false);
        ViewResult view = View(UmbfyViews.Page, notFound);
        view.StatusCode = StatusCodes.Status404NotFound;
        return view;
    }

    public override IActionResult Index()
    {
        string? template = UmbracoRouteValues.TemplateName;
        if (!string.IsNullOrWhiteSpace(template) &&
            _viewEngine.FindView(ControllerContext, template, isMainPage: false).Success)
        {
            return CurrentTemplate(CurrentPage);
        }

        return View(PackagedView, CurrentPage);
    }
}

/// <summary>Route hijack for <c>umbfyHome</c>.</summary>
public sealed class UmbfyHomeController : UmbfyPageControllerBase
{
    public UmbfyHomeController(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
    }
}

/// <summary>Route hijack for <c>umbfyPage</c>.</summary>
public sealed class UmbfyPageController : UmbfyPageControllerBase
{
    public UmbfyPageController(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
    }
}

/// <summary>Route hijack for <c>umbfyArticle</c>.</summary>
public sealed class UmbfyArticleController : UmbfyPageControllerBase
{
    public UmbfyArticleController(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
    }

    protected override string PackagedView => UmbfyViews.Article;

    protected override string? RequiredFeature => Licensing.UmbfyFeatureCatalog.BlogKey;
}
