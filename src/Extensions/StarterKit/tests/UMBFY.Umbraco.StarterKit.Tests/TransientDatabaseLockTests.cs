using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// A first install makes several hundred saves. When the database says it is busy part way through, the run has
/// to be resumable rather than leave a half-provisioned site, so the installer has to tell a busy database apart
/// from a real schema failure.
/// </summary>
public sealed class TransientDatabaseLockTests
{
    [Theory]
    [InlineData("SQLite Error 5: 'database is locked'.")]
    [InlineData("SQLite Error 6: 'database table is locked'.")]
    [InlineData("Transaction (Process ID 55) was deadlocked on lock resources")]
    [InlineData("Timeout expired. The timeout period elapsed prior to completion of the operation.")]
    [InlineData("Lock request time out period exceeded.")]
    public void ABusyDatabase_IsTransient(string message)
        => Assert.True(StarterKitComponentSchemaInstaller.IsTransientDatabaseLock(new InvalidOperationException(message)));

    [Theory]
    [InlineData("The document type alias 'umbfyHero' is already in use.")]
    [InlineData("Object reference not set to an instance of an object.")]
    [InlineData("no such table: umbracoNode")]
    public void ARealFailure_IsNotTransient(string message)
        => Assert.False(StarterKitComponentSchemaInstaller.IsTransientDatabaseLock(new InvalidOperationException(message)));

    [Fact]
    public void AWrappedLock_IsTransient()
        => Assert.True(StarterKitComponentSchemaInstaller.IsTransientDatabaseLock(
            new InvalidOperationException("Saving the data type failed.",
                new InvalidOperationException("SQLite Error 5: 'database is locked'."))));

    [Fact]
    public void NoException_IsNotTransient()
        => Assert.False(StarterKitComponentSchemaInstaller.IsTransientDatabaseLock(null));

    [Fact]
    public void TheDiagnostic_IsStable()
        => Assert.Equal("transient-database-lock", StarterKitComponentSchemaInstaller.TransientLockDiagnostic);
}
