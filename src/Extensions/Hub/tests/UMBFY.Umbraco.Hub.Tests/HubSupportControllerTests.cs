using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.EnvironmentManager.HubRegistration;
using UMBFY.Umbraco.Hub.Api;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Diagnostics;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubSupportControllerTests
{
    [Fact]
    public async Task Unauthenticated_Support_Is_Unauthorized()
    {
        HubSupportController controller = CreateController(user: null);
        Assert.IsType<UnauthorizedResult>(controller.GetSupportOptions());
        Assert.IsType<UnauthorizedResult>(await controller.SubmitFeedback(
            new HubFeedbackSubmitRequestModel
            {
                Type = nameof(UmbfyFeedbackType.GeneralFeedback),
                Title = "t",
                Description = "d",
            },
            CancellationToken.None));
    }

    [Fact]
    public async Task Viewer_Without_Section_Is_Forbidden()
    {
        HubSupportController controller = CreateController(user: CreateUser(withSection: false));
        Assert.IsType<ForbidResult>(controller.GetSupportOptions());
        Assert.IsType<ForbidResult>(await controller.ListFeedback());
    }

    [Fact]
    public async Task Section_User_Can_Submit_And_List_Own_Feedback()
    {
        HubSupportController controller = CreateController(user: CreateUser(withSection: true));
        OkObjectResult optionsOk = Assert.IsType<OkObjectResult>(controller.GetSupportOptions());
        HubSupportOptionsResponseModel options = Assert.IsType<HubSupportOptionsResponseModel>(optionsOk.Value);
        Assert.True(options.CanSubmitFeedback);
        Assert.Contains(options.Packages, item => item.PackageId == MediaOrderConstants.PackageId);

        OkObjectResult submitOk = Assert.IsType<OkObjectResult>(await controller.SubmitFeedback(
            new HubFeedbackSubmitRequestModel
            {
                Type = nameof(UmbfyFeedbackType.GeneralFeedback),
                PackageId = MediaOrderConstants.PackageId,
                Title = "Nice",
                Description = "Works well",
                Category = nameof(UmbfyFeedbackCategory.Usability),
            },
            CancellationToken.None));

        HubFeedbackResponseModel submitted = Assert.IsType<HubFeedbackResponseModel>(submitOk.Value);
        Assert.Equal(nameof(UmbfyFeedbackStatus.SubmittedLocally), submitted.Status);
        Assert.Equal(nameof(UmbfySubmissionMode.LocalOnly), submitted.SubmissionMode);

        OkObjectResult listOk = Assert.IsType<OkObjectResult>(await controller.ListFeedback());
        HubFeedbackListResponseModel list = Assert.IsType<HubFeedbackListResponseModel>(listOk.Value);
        Assert.Single(list.Items);
        Assert.Equal(submitted.Id, list.Items[0].Id);
    }

    [Fact]
    public async Task Ratings_Return_NotRated_Without_Fake_Aggregate()
    {
        HubSupportController controller = CreateController(user: CreateUser(withSection: true));
        OkObjectResult ok = Assert.IsType<OkObjectResult>(
            await controller.GetRating(MediaOrderConstants.PackageId, CancellationToken.None));
        HubRatingResponseModel rating = Assert.IsType<HubRatingResponseModel>(ok.Value);
        Assert.True(rating.NotRated);
        Assert.Null(rating.Stars);

        OkObjectResult saved = Assert.IsType<OkObjectResult>(await controller.SaveRating(
            MediaOrderConstants.PackageId,
            new HubRatingSaveRequestModel { Stars = 4, Comment = "solid" },
            CancellationToken.None));
        HubRatingResponseModel after = Assert.IsType<HubRatingResponseModel>(saved.Value);
        Assert.False(after.NotRated);
        Assert.Equal(4, after.Stars);
    }

    [Fact]
    public async Task Diagnostics_Require_Section_Access()
    {
        HubSupportController forbidden = CreateController(user: CreateUser(withSection: false));
        Assert.IsType<ForbidResult>(await forbidden.GetDiagnostics(CancellationToken.None));

        HubSupportController allowed = CreateController(user: CreateUser(withSection: true));
        OkObjectResult ok = Assert.IsType<OkObjectResult>(await allowed.GetDiagnostics(CancellationToken.None));
        HubDiagnosticsListResponseModel body = Assert.IsType<HubDiagnosticsListResponseModel>(ok.Value);
        Assert.Contains(body.Items, item => item.PackageId == HubConstants.PackageId);
    }

    private static HubSupportController CreateController(IUser? user)
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-hub-support-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string feedbackFile = Path.Combine(root, "feedback.json");
        string ratingsFile = Path.Combine(root, "ratings.json");

        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new MediaOrderUmbfyPackage(),
            new CollaborationUmbfyPackage(),
            new ContentGuardUmbfyPackage(),
            new EnvironmentManagerUmbfyPackage(),
            new HubUmbfyPackage(),
        ]);

        var feedbackStore = new JsonFileUmbfyFeedbackStore(feedbackFile);
        var ratingStore = new JsonFileUmbfyRatingStore(ratingsFile);
        var attachments = new FileUmbfyAttachmentStore(Path.Combine(root, "attachments"));
        IUmbfyPackageDiagnosticsProvider[] providers =
        [
            new UmbfyHubDiagnosticsProvider(registry, umbracoVersion: null),
        ];

        var diagnostics = new UmbfyDiagnosticsAggregator(
            providers,
            registry,
            NullLogger<UmbfyDiagnosticsAggregator>.Instance);

        var feedbackService = new UmbfyFeedbackService(
            feedbackStore,
            registry,
            diagnostics,
            new LocalUmbfyEcosystemClient(),
            Microsoft.Extensions.Options.Options.Create(new UMBFY.Umbraco.Shared.Ecosystem.UmbfyEcosystemOptions()),
            NullLogger<UmbfyFeedbackService>.Instance,
            new SimpleServiceProvider());

        var ratingService = new UmbfyRatingService(
            ratingStore,
            registry,
            new LocalUmbfyEcosystemClient(),
            NullLogger<UmbfyRatingService>.Instance);

        return new HubSupportController(
            registry,
            feedbackService,
            ratingService,
            diagnostics,
            attachments,
            feedbackStore,
            providers,
            new FakeBackOfficeSecurityAccessor(user));
    }

    private static IUser CreateUser(bool withSection)
    {
        FakeUser user = new();
        user.AllowedSections = withSection ? [HubConstants.SectionAlias] : ["content"];
        return user;
    }

    private sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new FakeBackOfficeSecurity(user);
    }

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;

        public bool IsAuthenticated() => user is not null;

        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }

    private sealed class SimpleServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
