using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.SiteTransfer.Api;
using UMBFY.Umbraco.SiteTransfer.Api.Models;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Api;

/// <summary>
/// These endpoints used to ask only "is someone logged in?", so an editor could mint this site's inbound
/// key or approve a production deployment.
/// </summary>
public sealed class ManagementEndpointPermissionTests
{
    // The services are null on purpose: a refusal must happen before any of them is touched, and a user who is
    // let through gets as far as the null service.
    public static TheoryData<string, string> Guarded => new()
    {
        { "credentials/list", SiteTransferPermissions.ManageEnvironments },
        { "credentials/rotate", SiteTransferPermissions.ManageEnvironments },
        { "credentials/revoke", SiteTransferPermissions.ManageEnvironments },
        { "credentials/generate", SiteTransferPermissions.ManageEnvironments },
        { "environments/register", SiteTransferPermissions.ManageEnvironments },
        { "environments/update", SiteTransferPermissions.ManageEnvironments },
        { "environments/delete", SiteTransferPermissions.ManageEnvironments },
        { "routes/upsert", SiteTransferPermissions.ManageEnvironments },
        { "routes/delete", SiteTransferPermissions.ManageEnvironments },
        { "drift/baseline", SiteTransferPermissions.ManageEnvironments },
        { "setup/save", SiteTransferPermissions.ManageEnvironments },
        { "approvals/approve", SiteTransferPermissions.ApprovePromotion },
        { "approvals/reject", SiteTransferPermissions.ApprovePromotion },
        { "approvals/cancel", SiteTransferPermissions.ExecutePromotion },
        { "deployments/cancel", SiteTransferPermissions.ExecutePromotion },
        { "deploy/content", SiteTransferPermissions.ExecutePromotion },
        { "deploy/approved", SiteTransferPermissions.ExecutePromotion },
    };

    [Theory]
    [MemberData(nameof(Guarded))]
    public async Task Refuses_AUserWithoutTheVerb(string endpoint, string verb)
    {
        string[] everythingElse = new[]
        {
            SiteTransferPermissions.ManageEnvironments,
            SiteTransferPermissions.VerifyPromotion,
            SiteTransferPermissions.RecoverPromotion,
        }.Where(v => v != verb).ToArray();

        var refused = Assert.IsType<ObjectResult>(await Call(endpoint, FakeUser.With(everythingElse)));
        Assert.Equal(403, refused.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Guarded))]
    public async Task Lets_TheVerbAndAdministratorsThrough(string endpoint, string verb)
    {
        await AssertReachesTheService(endpoint, FakeUser.With(verb));
        await AssertReachesTheService(endpoint, FakeUser.Instance);
    }

    [Theory]
    [MemberData(nameof(Guarded))]
    public async Task Anonymous_IsUnauthorized(string endpoint, string verb)
    {
        _ = verb;
        Assert.IsType<UnauthorizedResult>(await Call(endpoint, null));
    }

    private static async Task AssertReachesTheService(string endpoint, IUser user)
    {
        try
        {
            Assert.IsNotType<ObjectResult>(await Call(endpoint, user));
        }
        catch (NullReferenceException)
        {
            // Past the permission check, into the service this test leaves out.
        }
    }

    private static Task<IActionResult> Call(string endpoint, IUser? user)
    {
        var security = new FakeBackOfficeSecurityAccessor(user);
        Guid id = Guid.NewGuid();
        var credentials = new CredentialsController(null!, security);
        var environments = new EnvironmentsController(null!, null!, null!, null!, security, null!);
        var routes = new PromotionRoutesController(null!, security);
        var approvals = new ApprovalsController(null!, security);
        return endpoint switch
        {
            "credentials/list" => credentials.List(id),
            "credentials/rotate" => credentials.Rotate(id),
            "credentials/revoke" => credentials.Revoke(id),
            "credentials/generate" => credentials.GenerateLocalInbound(),
            "environments/register" => environments.Register(null!),
            "environments/update" => environments.Update(id, null!),
            "environments/delete" => environments.Delete(id),
            "routes/upsert" => routes.Upsert(null),
            "routes/delete" => routes.Delete(id),
            "drift/baseline" => new DriftController(null!, null!, security).SetBaseline(id, null!),
            "setup/save" => new SetupController(null!, null!, security).Save(null),
            "approvals/approve" => approvals.Approve(id, null),
            "approvals/reject" => approvals.Reject(id, null),
            "approvals/cancel" => approvals.Cancel(id, null),
            "deploy/approved" => new DeployController(null!, null!, null!, null!, null!, null!, security).DeployApproved(id),
            "deploy/content" => new DeployController(null!, null!, null!, null!, null!, null!, security).Preview(
                new DeployPreviewRequestModel { Content = new DeployContentRequestModel { Documents = [id] } }),
            "deployments/cancel" => new DeploymentsController(null!, null!, null!, null!, security).Cancel(id),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
    }
}
