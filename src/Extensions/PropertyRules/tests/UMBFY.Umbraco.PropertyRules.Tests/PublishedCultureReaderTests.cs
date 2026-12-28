using UMBFY.Umbraco.PropertyRules.Internal;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// Reading the publishing cultures must not depend on which interface declares them.
/// <para>
/// Umbraco 18 moved that property off <c>IContent</c> onto an interface Umbraco 17 does not
/// have. A package compiled against 17, as ADR-0003 requires, therefore threw
/// <c>MissingMethodException</c> on an 18 host and -- because the publish handler fails
/// open -- published documents whose conditionally required properties were empty. These
/// tests pin the by-name lookup that replaced the direct call.
/// </para>
/// </summary>
public sealed class PublishedCultureReaderTests
{
    private sealed class WithProperty
    {
        public IEnumerable<string> PublishedCultures { get; init; } = Array.Empty<string>();
    }

    private sealed class WithoutProperty
    {
        public string Name => "no publishing state here";
    }

    private sealed class WithWrongType
    {
        public int PublishedCultures => 3;
    }

    private abstract class PublishableBase
    {
        public IEnumerable<string> PublishedCultures => new[] { "en-US" };
    }

    private sealed class InheritsProperty : PublishableBase;

    [Fact]
    public void Reads_the_cultures_when_the_host_exposes_them()
    {
        object content = new WithProperty { PublishedCultures = new[] { "en-US", "da-DK" } };

        Assert.Equal(new[] { "en-US", "da-DK" }, PublishedCultureReader.Read(content));
        Assert.True(PublishedCultureReader.IsAvailableOn(content));
    }

    [Fact]
    public void Finds_a_property_declared_on_a_base_type()
    {
        // Umbraco 18 declares it on a base class, not on the concrete content type.
        Assert.Equal(new[] { "en-US" }, PublishedCultureReader.Read(new InheritsProperty()));
    }

    [Fact]
    public void Yields_nothing_rather_than_throwing_when_the_property_is_absent()
    {
        object content = new WithoutProperty();

        Assert.Empty(PublishedCultureReader.Read(content));
        Assert.False(PublishedCultureReader.IsAvailableOn(content));
    }

    [Fact]
    public void Yields_nothing_when_the_property_is_not_a_culture_list()
    {
        Assert.Empty(PublishedCultureReader.Read(new WithWrongType()));
    }

    [Fact]
    public void Reads_the_same_type_twice_without_error()
    {
        // The lookup is cached per type; a second read must still return the live value.
        var first = new WithProperty { PublishedCultures = new[] { "en-US" } };
        var second = new WithProperty { PublishedCultures = new[] { "da-DK" } };

        Assert.Equal(new[] { "en-US" }, PublishedCultureReader.Read(first));
        Assert.Equal(new[] { "da-DK" }, PublishedCultureReader.Read(second));
    }
}
