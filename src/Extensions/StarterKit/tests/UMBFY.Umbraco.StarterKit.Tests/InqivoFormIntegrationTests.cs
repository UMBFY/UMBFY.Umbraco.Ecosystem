using System.Text.Json;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class InqivoFormIntegrationTests
{
    [Fact]
    public void OptionalGridAndStampPreserveExistingBlocks()
    {
        var original = BlockGridLayout.BuildConfiguration(null);
        var installed = BlockGridLayout.BuildConfiguration(original, includeInqivo: true);
        string originalJson = JsonSerializer.Serialize(original);
        string installedJson = JsonSerializer.Serialize(installed);
        Assert.DoesNotContain(ComponentSchemaAliases.InqivoFormContentKey.ToString(), originalJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(ComponentSchemaAliases.InqivoFormContentKey.ToString(), installedJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(SiteBuilderAliases.ContactFormBlockKey.ToString(), installedJson, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(SiteBuilderAliases.ContactFormSettingsKey.ToString(), installedJson, StringComparison.OrdinalIgnoreCase);
        Assert.True(BlockGridLayout.IsEquivalent(installed, BlockGridLayout.BuildConfiguration(installed, includeInqivo: true)));
        StarterKitOptions options = new();
        string stamp = StarterKitSchemaStartupHandler.CurrentStamp(options);
        Assert.Equal(stamp + InqivoFormIntegration.SchemaStamp, StarterKitSchemaStartupHandler.CurrentStamp(options, includeInqivo: true));
        Assert.Contains(ComponentSchemaAliases.InqivoFormContentKey, StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets);
        Assert.Equal(UmbfyFeatureCatalog.FormsKey, UmbfyFeatureCatalog.ForElement(ComponentSchemaAliases.InqivoFormContent)?.Key);
        Assert.True(UmbfyFeatureCatalog.ForElement(ComponentSchemaAliases.InqivoFormContent)?.Core == true);
    }

    [Fact]
    public void NativeRendererMustBeUniquelyRegistered()
    {
        Assert.False(InqivoFormIntegration.IsAvailable(null));
        Assert.False(InqivoFormIntegration.IsAvailable(new Descriptors("Other")));
        Assert.False(InqivoFormIntegration.IsAvailable(new Descriptors("InqivoForm", "InqivoForm")));
        Assert.True(InqivoFormIntegration.IsAvailable(new Descriptors("Other", "InqivoForm")));
    }

    [Fact]
    public void StablePlacementUsesTheEntireBlockKey()
    {
        Guid first = Guid.Parse("10000000-0000-4000-8000-000000000001");
        Guid second = Guid.Parse("10000000-0000-4000-8000-000000000002");
        Assert.Equal("sk-10000000000040008000000000000001", InqivoFormIntegration.Instance(first));
        Assert.NotEqual(InqivoFormIntegration.Instance(first), InqivoFormIntegration.Instance(second));
    }

    [Fact]
    public void SectionIsEmittedOnlyWhenNativeRendererReturnsMarkup()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        var model = new MarketingRenderModel<InqivoFormContent>(
            new(Guid.NewGuid(), "sk-test", "<unsafe>", null, "Introduction"), "standard",
            StarterKitConstants.DefaultThemeId, "umbfy-block umbfy-inqivo-form");
        Assert.Empty(renderer.RenderInqivoForm(model, HtmlString.Empty));
        string rendered = renderer.RenderInqivoForm(model, new HtmlString("<form><input name=\"native\" /></form>"));
        Assert.Contains("umbfy-inqivo-form__body", rendered, StringComparison.Ordinal);
        Assert.Contains("&lt;unsafe&gt;", rendered, StringComparison.Ordinal);
        Assert.Contains("<form><input name=\"native\" /></form>", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("<unsafe>", rendered, StringComparison.Ordinal);
        Assert.DoesNotContain("Introduction", renderer.RenderInqivoForm(model with { ShowIntro = false }, new HtmlString("<form></form>")), StringComparison.Ordinal);
    }

    internal sealed class Descriptors(params string[] names) : IViewComponentDescriptorCollectionProvider
    {
        public ViewComponentDescriptorCollection ViewComponents { get; } =
            new(names.Select(name => new ViewComponentDescriptor { ShortName = name }).ToArray(), 0);
    }
}
