using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Api;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Services.ContentTypeEditing;
using Umbraco.Cms.Web.Common.Authorization;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

/// <summary>Finalization security guards: section policies on every endpoint and the site's upload rules.</summary>
public sealed class MediaOrderSecurityTests
{
    private static readonly Type[] Controllers = typeof(QueryController).Assembly
        .GetTypes()
        .Where(t => !t.IsAbstract && typeof(ManagementApiControllerBase).IsAssignableFrom(t))
        .ToArray();

    // Controllers whose endpoints change media, read whole-library figures, or upload files.
    private static readonly string[] MediaSectionOnly =
    [
        nameof(BulkController), nameof(ReplacementController), nameof(InsightsController),
        nameof(DuplicatesController), nameof(IndexController), nameof(ImportController),
    ];

    [Fact]
    public void EveryController_DeclaresASectionPolicy()
    {
        Assert.NotEmpty(Controllers);
        foreach (Type controller in Controllers)
        {
            string[] policies = DeclaredPolicies(controller);
            Assert.True(
                policies.Any(p => p is AuthorizationPolicies.SectionAccessMedia or AuthorizationPolicies.SectionAccessForMediaTree),
                $"{controller.Name} declares no Media section policy");
        }
    }

    [Fact]
    public void MutatingAndLibraryWideControllers_RequireTheMediaSection()
    {
        foreach (Type controller in Controllers.Where(c => MediaSectionOnly.Contains(c.Name)))
        {
            Assert.Contains(AuthorizationPolicies.SectionAccessMedia, DeclaredPolicies(controller));
        }
    }

    [Theory]
    [InlineData("photo.jpg", true)]
    [InlineData("brochure.PDF", true)]
    [InlineData("payload.exe", false)]
    [InlineData("view.cshtml", false)]
    [InlineData("web.config", false)]
    [InlineData("noextension", false)]
    public void UploadPolicy_FollowsSiteRules_AndHardDenyList(string fileName, bool allowed)
    {
        var policy = new MediaUploadPolicy(new StaticOptionsMonitor<ContentSettings>(new ContentSettings()), FakeMediaTypes());
        Assert.Equal(allowed, policy.IsExtensionAllowed(policy.GetExtension(fileName)));
    }

    [Fact]
    public void UploadPolicy_RespectsTheSitesAllowList()
    {
        var settings = new ContentSettings { AllowedUploadedFileExtensions = new HashSet<string> { "jpg" } };
        var policy = new MediaUploadPolicy(new StaticOptionsMonitor<ContentSettings>(settings), FakeMediaTypes());

        Assert.True(policy.IsExtensionAllowed("jpg"));
        Assert.False(policy.IsExtensionAllowed("svg"));
    }

    // The Umbraco base controller adds its own back-office [Authorize]; only the controller's own declarations matter here.
    private static string[] DeclaredPolicies(Type controller) => controller
        .GetCustomAttributes<AuthorizeAttribute>(inherit: false)
        .Select(a => a.Policy)
        .OfType<string>()
        .ToArray();

    private static IMediaTypeEditingService FakeMediaTypes() =>
        DispatchProxy.Create<IMediaTypeEditingService, NotUsedProxy>();

    public class NotUsedProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new NotSupportedException(targetMethod?.Name);
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue { get; } = value;

        public T Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
