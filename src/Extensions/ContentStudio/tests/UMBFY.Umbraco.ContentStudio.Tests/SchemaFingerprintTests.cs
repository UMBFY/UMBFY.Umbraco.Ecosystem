using System.Reflection;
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

    [Fact]
    public void Fingerprint_Changes_WhenDataTypeConfigurationChanges()
    {
        var configuration = new Dictionary<string, object>
        {
            ["blocks"] = new[] { new { label = "A" } },
        };
        IDataType dataType = DataTypeProxy.Create(
            Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
            "Umbraco.BlockGrid",
            new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            configuration);

        string before = SchemaFingerprint.Compute([], [dataType], ["en-US"]);
        configuration["blocks"] = new[] { new { label = "B" } };
        string after = SchemaFingerprint.Compute([], [dataType], ["en-US"]);

        Assert.NotEqual(before, after);
    }

    // Must remain unsealed — DispatchProxy generates a subclass.
    private class DataTypeProxy : DispatchProxy
    {
        private Guid _key;
        private string _editorAlias = string.Empty;
        private DateTime _updateDate;
        private IDictionary<string, object> _configuration = new Dictionary<string, object>();

        public static IDataType Create(
            Guid key,
            string editorAlias,
            DateTime updateDate,
            IDictionary<string, object> configuration)
        {
            var proxy = Create<IDataType, DataTypeProxy>()
                ?? throw new InvalidOperationException("Unable to proxy IDataType.");
            var impl = (DataTypeProxy)(object)proxy;
            impl._key = key;
            impl._editorAlias = editorAlias;
            impl._updateDate = updateDate;
            impl._configuration = configuration;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            string name = targetMethod?.Name ?? string.Empty;
            return name switch
            {
                "get_Key" => _key,
                "get_EditorAlias" => _editorAlias,
                "get_UpdateDate" => _updateDate,
                "get_ConfigurationData" => _configuration,
                _ => throw new InvalidOperationException($"Unexpected IDataType member {name} in fingerprint test."),
            };
        }
    }
}
