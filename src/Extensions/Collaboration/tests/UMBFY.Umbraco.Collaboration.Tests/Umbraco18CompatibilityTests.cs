using System.Reflection;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class Umbraco18CompatibilityTests
{
    [Fact]
    public void Package_TargetsUmbraco17Through18Range()
    {
        Assert.Equal("UMBFY.Umbraco.Collaboration", CollaborationConstants.PackageId);
        Assert.Equal("UMBFY Collaboration for Umbraco", CollaborationConstants.PackageTitle);
    }

    [Fact]
    public void Package_UsesSignalRTransportRegistration()
    {
        Assert.Equal("/umbraco/collaborationHub", CollaborationConstants.HubPath);
        Assert.Contains(typeof(ICollaborationModule), typeof(CollaborationModule).GetInterfaces());
        Assert.Contains(
            typeof(Contracts.ICollaborationRealtimeTransport),
            typeof(SignalRCollaborationRealtimeTransport).GetInterfaces());
    }

    [Fact]
    public void DisplayNameLookup_Stores_IContentServiceBase_Not_Raw_IContentService_Fields()
    {
        // U18 removed IContentService.GetById(Guid). Fields must be IContentServiceBase<T>
        // so call sites cannot JIT-bind the missing method (hub SetCurrentResource crash).
        FieldInfo[] fields = typeof(UmbracoCollaborationResourceDisplayNameLookup)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.Contains(
            fields,
            f => f.FieldType == typeof(IContentServiceBase<IContent>));
        Assert.Contains(
            fields,
            f => f.FieldType == typeof(IContentServiceBase<IMedia>));
        Assert.DoesNotContain(
            fields,
            f => f.FieldType == typeof(IContentService) || f.FieldType == typeof(IMediaService));
    }

    [Fact]
    public void RevisionResolver_Stores_IContentServiceBase_Not_Raw_IContentService_Fields()
    {
        FieldInfo[] fields = typeof(UmbracoCollaborationResourceRevisionResolver)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.Contains(
            fields,
            f => f.FieldType == typeof(IContentServiceBase<IContent>));
        Assert.Contains(
            fields,
            f => f.FieldType == typeof(IContentServiceBase<IMedia>));
        Assert.DoesNotContain(
            fields,
            f => f.FieldType == typeof(IContentService) || f.FieldType == typeof(IMediaService));
    }
}
