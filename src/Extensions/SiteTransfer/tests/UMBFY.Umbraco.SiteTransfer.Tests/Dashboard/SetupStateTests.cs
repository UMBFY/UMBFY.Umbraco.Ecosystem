using UMBFY.Umbraco.SiteTransfer.Domain.Setup;
using UMBFY.Umbraco.SiteTransfer.Persistence;
using UMBFY.Umbraco.SiteTransfer.Services;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Dashboard;

public sealed class SetupStateTests
{
    [Fact]
    public async Task SaveAndGet_Roundtrip()
    {
        var service = new SetupStateService(new InMemorySetupStateStore());
        SetupState saved = await service.SaveAsync(
        [
            SetupStep.CurrentEnvironmentIdentified,
            SetupStep.RemoteAccessConfigured,
            SetupStep.Completed,
        ]);

        SetupState loaded = await service.GetAsync();
        Assert.Contains(SetupStep.Completed, loaded.CompletedSteps);
        Assert.False(loaded.IsIncomplete);
        Assert.NotNull(loaded.CompletedUtc);
        Assert.Equal(saved.CompletedSteps.Count, loaded.CompletedSteps.Count);
    }
}
