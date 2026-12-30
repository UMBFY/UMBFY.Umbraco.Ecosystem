using System.Reflection;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The Choice editor reads its <c>items</c> as "value|Label" entries split on commas and new lines
/// (Client/src/shared/choice.ts). A comma inside a label splits it into extra options that store values the
/// renderer does not know.
/// </summary>
public sealed class ChoiceItemsTests
{
    public static TheoryData<string> ItemLists()
    {
        TheoryData<string> data = [];
        foreach (FieldInfo field in typeof(StarterKitComponentSchemaInstaller)
                     .GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                     .Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.EndsWith("Items", StringComparison.Ordinal)))
        {
            if (field.GetRawConstantValue() is string items && items.Contains('|', StringComparison.Ordinal))
            {
                data.Add(field.Name);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ItemLists))]
    public void EveryEntry_HasAValueAndALabel_WhenSplitLikeTheChoiceEditor(string name)
    {
        string items = Items(name);

        foreach (string entry in Split(items))
        {
            string[] parts = entry.Split('|');
            Assert.True(parts.Length == 2, $"{name}: \"{entry}\" is not value|Label; a label holds a comma or a bar.");
            Assert.False(string.IsNullOrWhiteSpace(parts[0]), $"{name}: \"{entry}\" has no value.");
            Assert.DoesNotContain(' ', parts[0].Trim());
        }
    }

    [Fact]
    public void CountdownUnits_OfferExactlyTheUnitsTheCountdownRenders()
    {
        string[] values = Split(StarterKitComponentSchemaInstaller.CountdownUnitItems).Select(e => e.Split('|')[0].Trim()).ToArray();

        Assert.Equal(CountdownLayout.UnitChoices, values);
        Assert.All(values, v => Assert.Equal(v, CountdownLayout.Units(v)));
    }

    [Fact]
    public void CountdownEnd_OffersExactlyTheEndingsTheCountdownRenders()
    {
        string[] values = Split(StarterKitComponentSchemaInstaller.CountdownEndItems).Select(e => e.Split('|')[0].Trim()).ToArray();

        Assert.All(values, v => Assert.Equal(v, CountdownLayout.WhenEnded(v)));
    }

    private static string Items(string name) =>
        (string)typeof(StarterKitComponentSchemaInstaller)
            .GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetRawConstantValue()!;

    private static IEnumerable<string> Split(string items) =>
        items.Split([',', '\n'], StringSplitOptions.None).Where(e => e.Trim().Length > 0);
}
