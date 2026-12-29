using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// Portal/commerce API tests share DevelopmentEmailSender's static hooks and a class-fixture DB;
/// run them serially to avoid flaky email-token races.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PortalApiTestCollection : ICollectionFixture<PortalApiFactory>
{
    public const string Name = "PortalApi";
}
