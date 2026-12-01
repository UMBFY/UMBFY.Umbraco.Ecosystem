using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Approval;

/// <summary>
/// Configuration reaching the approval policy.
/// </summary>
/// <remarks>
/// Nothing used to carry configuration into the policy: the composer registered the evaluator with
/// no arguments, so it fell back to <see cref="ApprovalPolicy.Default"/>. That default forbids
/// self-approval, which is right for a team and a dead end for one operator — a promotion they
/// requested could never be approved by anyone, and the UI simply stopped there.
/// </remarks>
public sealed class ApprovalOptionsTests
{
    [Fact]
    public void A_site_that_says_nothing_still_needs_a_second_pair_of_eyes()
    {
        ApprovalPolicy policy = new ApprovalOptions().ToPolicy();

        Assert.False(policy.RequesterCanApproveOwnPlan);
        Assert.Equal(1, policy.StandardRequiredApprovals);
    }

    [Fact]
    public void Self_approval_is_carried_through_when_the_site_turns_it_on()
    {
        ApprovalPolicy policy = new ApprovalOptions { RequesterCanApproveOwnPlan = true }.ToPolicy();

        Assert.True(policy.RequesterCanApproveOwnPlan);
    }

    [Fact]
    public void Approval_counts_are_carried_through()
    {
        ApprovalPolicy policy = new ApprovalOptions
        {
            StandardRequiredApprovals = 2,
            HighRiskRequiredApprovals = 3,
            DestructiveRequiredApprovals = 4,
        }.ToPolicy();

        Assert.Equal(2, policy.StandardRequiredApprovals);
        Assert.Equal(3, policy.HighRiskRequiredApprovals);
        Assert.Equal(4, policy.DestructiveRequiredApprovals);
    }

    [Fact]
    public void A_count_of_zero_cannot_switch_approval_off()
    {
        // Zero would mean a promotion needs no approval at all. A typo in appsettings.json must not
        // be able to remove the gate, so the policy floors every count at one.
        ApprovalPolicy policy = new ApprovalOptions
        {
            StandardRequiredApprovals = 0,
            HighRiskRequiredApprovals = -1,
            DestructiveRequiredApprovals = 0,
        }.ToPolicy();

        Assert.Equal(1, policy.StandardRequiredApprovals);
        Assert.Equal(1, policy.HighRiskRequiredApprovals);
        Assert.Equal(1, policy.DestructiveRequiredApprovals);
    }
}
