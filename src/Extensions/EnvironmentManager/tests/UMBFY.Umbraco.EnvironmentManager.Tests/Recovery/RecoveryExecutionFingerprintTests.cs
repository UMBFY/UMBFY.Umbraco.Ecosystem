using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Recovery;

public sealed class RecoveryExecutionFingerprintTests
{
    [Fact]
    public void Compute_IsDeterministic_AndIgnoresOrderOfIdenticalStepList()
    {
        string[] steps = ["aaa", "bbb", "ccc"];
        string a = RecoveryExecutionFingerprint.Compute("1", "1", "plan-fp", steps);
        string b = RecoveryExecutionFingerprint.Compute("1", "1", "plan-fp", steps);
        Assert.Equal(a, b);
        Assert.False(string.IsNullOrWhiteSpace(a));
    }

    [Fact]
    public void Compute_Changes_WhenPlanFingerprintChanges()
    {
        string[] steps = ["aaa", "bbb"];
        string a = RecoveryExecutionFingerprint.Compute("1", "1", "plan-a", steps);
        string b = RecoveryExecutionFingerprint.Compute("1", "1", "plan-b", steps);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Compute_Changes_WhenStepFingerprintsChange()
    {
        string a = RecoveryExecutionFingerprint.Compute("1", "1", "plan", ["s1", "s2"]);
        string b = RecoveryExecutionFingerprint.Compute("1", "1", "plan", ["s1", "s2x"]);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void MapToPlanOperation_MapsRecoverySemantics()
    {
        Assert.Equal(PlanOperation.Create, RecoveryRestoreSupport.MapToPlanOperation(RecoveryOperation.RestoreDeleted));
        Assert.Equal(PlanOperation.Update, RecoveryRestoreSupport.MapToPlanOperation(RecoveryOperation.RestoreModified));
        Assert.Equal(PlanOperation.Delete, RecoveryRestoreSupport.MapToPlanOperation(RecoveryOperation.RemoveCreated));
        Assert.Equal(PlanOperation.NoOp, RecoveryRestoreSupport.MapToPlanOperation(RecoveryOperation.NoOp));
        Assert.Null(RecoveryRestoreSupport.MapToPlanOperation(RecoveryOperation.Blocked));
    }
}
