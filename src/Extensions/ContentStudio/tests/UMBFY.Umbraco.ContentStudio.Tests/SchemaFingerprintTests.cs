using Umbraco.Cms.Core.Models;
using UMBFY.Umbraco.ContentStudio.Discovery;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class SchemaFingerprintTests
{
    [Fact]
    public void Fingerprint_IsStable_ForSameInputs()
    {
        IContentType[] types = [];
        IDataType[] dataTypes = [];
        string[] cultures = ["en-US", "da-DK"];

        string first = SchemaFingerprint.Compute(types, dataTypes, cultures);
        string second = SchemaFingerprint.Compute(types, dataTypes, cultures.Reverse());

        Assert.Equal(64, first.Length);
        Assert.Equal(first, second);
    }
}
