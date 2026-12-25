using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

public static class SchemaFingerprint
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
    };

    public static string Compute(
        IEnumerable<IContentType> contentTypes,
        IEnumerable<IDataType> dataTypes,
        IEnumerable<string> cultures)
    {
        var builder = new StringBuilder(4096);
        foreach (IContentType type in contentTypes.OrderBy(t => t.Key))
        {
            builder.Append(type.Key).Append('|')
                .Append(type.Alias).Append('|')
                .Append(type.IsElement).Append('|')
                .Append(type.UpdateDate.Ticks).Append(';');
            foreach (IPropertyType property in type.CompositionPropertyTypes.OrderBy(p => p.Alias))
            {
                builder.Append(property.Alias).Append(':')
                    .Append(property.DataTypeKey).Append(':')
                    .Append(property.PropertyEditorAlias).Append(':')
                    .Append(property.Mandatory).Append(',');
            }

            builder.AppendLine();
        }

        foreach (IDataType dataType in dataTypes.OrderBy(d => d.Key))
        {
            // Include configuration identity so allowance/layout edits invalidate even when
            // UpdateDate is unchanged or stale in the service cache.
            builder.Append(dataType.Key).Append('|')
                .Append(dataType.EditorAlias).Append('|')
                .Append(dataType.UpdateDate.Ticks).Append('|');
            AppendConfiguration(builder, dataType.ConfigurationData);
            builder.AppendLine();
        }

        foreach (string culture in cultures.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            builder.Append("culture:").AppendLine(culture);
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void AppendConfiguration(StringBuilder builder, IDictionary<string, object>? configuration)
    {
        if (configuration is null || configuration.Count == 0)
        {
            builder.Append("cfg:");
            return;
        }

        builder.Append("cfg:");
        foreach (KeyValuePair<string, object> pair in configuration.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            builder.Append(pair.Key).Append('=');
            try
            {
                builder.Append(JsonSerializer.Serialize(pair.Value, JsonOptions));
            }
            catch (NotSupportedException)
            {
                builder.Append(pair.Value?.ToString());
            }
            catch (JsonException)
            {
                builder.Append(pair.Value?.ToString());
            }

            builder.Append(';');
        }
    }
}
