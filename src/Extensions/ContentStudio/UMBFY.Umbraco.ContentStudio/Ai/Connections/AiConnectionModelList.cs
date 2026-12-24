using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.Connections;

/// <summary>The model that one job uses. A connection can allow several.</summary>
public sealed record AiModelUse(string? ModelId, bool Picture = false);

/// <summary>The models that jobs may use with a connection: its own text and picture model, and the ones an administrator added.</summary>
internal static class AiConnectionModelList
{
    private const string PictureModelSetting = IAiImageGenerator.ImageModelSettingId;

    internal const int MaxModels = 50;

    private sealed record Stored(string[]? Text, string[]? Picture);

    internal static IReadOnlyList<string> Text(AiConnectionDto connection) =>
        Distinct([connection.ModelId, .. Read(connection).Text ?? []]);

    internal static IReadOnlyList<string> Picture(AiConnectionDto connection) =>
        Distinct([Settings(connection).GetValueOrDefault(PictureModelSetting), .. Read(connection).Picture ?? []]);

    internal static string? Write(IEnumerable<string>? text, IEnumerable<string>? picture)
    {
        string[] texts = Validate(text);
        string[] pictures = Validate(picture);
        return texts.Length + pictures.Length == 0 ? null : JsonSerializer.Serialize(new Stored(texts, pictures));
    }

    /// <summary>The connection as this job uses it, or null when it does not allow the model. No model means its own.</summary>
    internal static AiConnectionDto? Select(AiConnectionDto connection, AiModelUse? use)
    {
        string model = use?.ModelId?.Trim() ?? string.Empty;
        if (use is { Picture: true })
        {
            IReadOnlyList<string> pictures = Picture(connection);
            if (model.Length == 0)
                model = pictures.Count > 0 ? pictures[0] : string.Empty;
            if (!pictures.Contains(model, StringComparer.Ordinal))
                return null;
            Dictionary<string, string> settings = Settings(connection);
            settings[PictureModelSetting] = model;
            return connection.With(connection.ModelId, JsonSerializer.Serialize(settings));
        }

        if (model.Length == 0 || model == connection.ModelId)
            return connection;
        return Text(connection).Contains(model, StringComparer.Ordinal) ? connection.With(model, connection.SettingsJson) : null;
    }

    private static Stored Read(AiConnectionDto connection)
    {
        try
        {
            return string.IsNullOrEmpty(connection.AllowedModelsJson)
                ? new Stored(null, null)
                : JsonSerializer.Deserialize<Stored>(connection.AllowedModelsJson) ?? new Stored(null, null);
        }
        catch (JsonException)
        {
            return new Stored(null, null);
        }
    }

    internal static Dictionary<string, string> Settings(AiConnectionDto connection)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(connection.SettingsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string[] Validate(IEnumerable<string>? models)
    {
        string[] list = [.. Distinct(models ?? [])];
        if (list.Length > MaxModels)
            throw new AiConnectionValidationException($"Choose at most {MaxModels} models.");
        if (list.Any(m => m.Length > ContentStudioAiConstants.MaxModelIdLength || m.Any(char.IsControl)))
            throw new AiConnectionValidationException("The name of a model is too long or contains control characters.");
        return list;
    }

    private static List<string> Distinct(IEnumerable<string?> models) =>
        [.. models.Select(m => m?.Trim() ?? string.Empty).Where(m => m.Length > 0).Distinct(StringComparer.Ordinal)];
}
