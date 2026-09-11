using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

public sealed class OrganizationStatusTests
{
    [Fact]
    public void Active_Organization_Can_Suspend_And_Archive()
    {
        var org = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "Acme",
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };

        Assert.True(org.CanAcceptInstallations);
        org.Suspend(DateTimeOffset.UtcNow);
        Assert.Equal(OrganizationStatus.Suspended, org.Status);
        Assert.False(org.CanAcceptInstallations);

        org.Activate(DateTimeOffset.UtcNow);
        org.Archive(DateTimeOffset.UtcNow);
        Assert.Equal(OrganizationStatus.Archived, org.Status);
        Assert.Throws<InvalidOperationException>(() => org.Activate(DateTimeOffset.UtcNow));
    }
}
