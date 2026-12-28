using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #268, security gate: the package's HTTP surface, held to what it is allowed to be.
///
/// Two kinds of endpoint ship in this package. The management API controllers are backoffice-only and must
/// every one of them carry an authorization policy. The handful of minimal endpoints are deliberately public,
/// because a visitor's browser calls them: the theme CSS, the fonts, the two form posts, the Instagram OAuth
/// callback, robots.txt and sitemap.xml. Each of those is listed here with what guards it, so adding another
/// public endpoint has to be a decision somebody makes in this file rather than a line that slips through.
/// </summary>
public sealed class Sk268ApiSurfaceTests
{
    private static readonly Assembly Package = typeof(StarterKitModule).Assembly;

    private static readonly string[] AllowedPolicies =
    [
        AuthorizationPolicies.SectionAccessContent,
        AuthorizationPolicies.SectionAccessSettings,
        AuthorizationPolicies.RequireAdminAccess,
    ];

    private static IEnumerable<Type> Controllers() => Package.GetTypes()
        .Where(t => t.IsClass && !t.IsAbstract && t.Name.EndsWith("Controller", StringComparison.Ordinal)
            && typeof(ControllerBase).IsAssignableFrom(t));

    [Fact]
    public void EveryManagementApiController_RequiresAnAuthorizationPolicy()
    {
        Type[] api = Controllers().Where(t => t.Namespace == "UMBFY.Umbraco.StarterKit.Api").ToArray();
        Assert.NotEmpty(api);

        foreach (Type controller in api)
        {
            // inherit: false on purpose — a controller states its own policy instead of leaning on the base
            // class's "any authenticated backoffice user", which is weaker than any of the three below.
            AuthorizeAttribute? authorize = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: false).FirstOrDefault();
            Assert.True(authorize is not null, $"{controller.Name} states no [Authorize] policy of its own");
            Assert.True(
                AllowedPolicies.Contains(authorize!.Policy, StringComparer.Ordinal),
                $"{controller.Name} uses the unknown policy \"{authorize.Policy}\"");
        }
    }

    [Fact]
    public void NothingInThePackage_OptsOutOfAuthorization()
    {
        List<string> anonymous = [];
        foreach (Type type in Package.GetTypes())
        {
            if (type.GetCustomAttributes<AllowAnonymousAttribute>(inherit: false).Any())
            {
                anonymous.Add(type.FullName!);
            }

            anonymous.AddRange(type
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<AllowAnonymousAttribute>(inherit: false).Any())
                .Select(m => $"{type.FullName}.{m.Name}"));
        }

        Assert.True(anonymous.Count == 0, "[AllowAnonymous] on: " + string.Join(", ", anonymous));
    }

    [Fact]
    public void TheStateChangingEndpointsOfTheStarterSites_AreAdminOnly()
    {
        Type controller = Package.GetType("UMBFY.Umbraco.StarterKit.Api.StarterSitesController")!;
        MethodInfo[] writes = controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpPostAttribute>().Any()
                || m.GetCustomAttributes<HttpPutAttribute>().Any()
                || m.GetCustomAttributes<HttpDeleteAttribute>().Any()
                || m.Name == "Export")
            .ToArray();
        Assert.NotEmpty(writes);

        // Creating a website, installing or removing the showcase, and deleting an enquiry: an administrator's
        // call. The bulk CSV export is a read, but it hands over every enquiry at once, so it is held here too.
        foreach (MethodInfo write in writes)
        {
            AuthorizeAttribute? own = write.GetCustomAttributes<AuthorizeAttribute>(inherit: false).FirstOrDefault();
            Assert.True(
                own?.Policy == AuthorizationPolicies.RequireAdminAccess,
                $"StarterSitesController.{write.Name} is not held to an administrator");
        }
    }

    /// <summary>
    /// The public endpoints, each with the reason it is public and what guards it. A new MapUmbfy… helper
    /// fails this test until it is listed, so "the site's browser calls it" is written down, not assumed.
    /// </summary>
    public static TheoryData<string, string> PublicEndpoints() => new()
    {
        { "MapUmbfyThemeAssets", "theme CSS, custom theme JS and self-hosted fonts; file names are validated and nothing outside the asset store is served" },
        { "MapUmbfyContactForm", "the contact form post; antiforgery, honeypot, a signed timing token and a per-visitor rate limit, and the recipient is read from published content" },
        { "MapUmbfyNewsletter", "the newsletter sign-up post; the same antiforgery and rate limiting" },
        { "MapUmbfyInstagramOAuth", "the OAuth callback Instagram redirects to; the state parameter is verified before anything is stored" },
        { "MapUmbfySiteEssentials", "robots.txt and sitemap.xml, which are public by definition" },
    };

    [Fact]
    public void ThePublicEndpoints_AreOnlyTheOnesThatHaveBeenAgreed()
    {
        string[] mapped = Package.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => m.Name.StartsWith("MapUmbfy", StringComparison.Ordinal)
                && typeof(IEndpointRouteBuilder).IsAssignableFrom(m.ReturnType))
            .Select(m => m.Name)
            .Distinct()
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        string[] agreed = PublicEndpoints()
            .Select(row => (string)row[0])
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(agreed, mapped);
    }
}
