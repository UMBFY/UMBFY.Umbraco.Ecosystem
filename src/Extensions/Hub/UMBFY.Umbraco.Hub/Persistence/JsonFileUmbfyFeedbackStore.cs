using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.Shared.Feedback;

namespace UMBFY.Umbraco.Hub.Persistence;

/// <summary>JSON-file feedback store under umbraco/Data/UMBFY.Hub/feedback.json.</summary>
public sealed class JsonFileUmbfyFeedbackStore : IUmbfyFeedbackStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonFileUmbfyFeedbackStore(IHostEnvironment hostEnvironment)
    {
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        _filePath = UmbfyHubDataPaths.FeedbackFile(hostEnvironment.ContentRootPath);
    }

    /// <summary>Test constructor with an explicit data file path.</summary>
    public JsonFileUmbfyFeedbackStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    public async Task AddAsync(UmbfyFeedbackSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            if (items.Exists(item => item.Id == submission.Id))
            {
                throw new InvalidOperationException($"Feedback submission '{submission.Id}' already exists.");
            }

            items.Add(submission);
            await WriteUnlockedAsync(items, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<UmbfyFeedbackSubmission?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return items.Find(item => item.Id == id);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UmbfyFeedbackSubmission>> ListAsync(
        int skip,
        int take,
        string? packageId = null,
        UmbfyFeedbackType? type = null,
        string? localUserKey = null,
        CancellationToken cancellationToken = default)
    {
        if (skip < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(skip));
        }

        if (take < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(take));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IEnumerable<UmbfyFeedbackSubmission> query = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(packageId))
            {
                query = query.Where(item =>
                    string.Equals(item.PackageId, packageId, StringComparison.OrdinalIgnoreCase));
            }

            if (type is { } feedbackType)
            {
                query = query.Where(item => item.Type == feedbackType);
            }

            if (!string.IsNullOrWhiteSpace(localUserKey))
            {
                query = query.Where(item =>
                    string.Equals(item.LocalUserKey, localUserKey, StringComparison.Ordinal));
            }

            return query
                .OrderByDescending(item => item.CreatedUtc)
                .Skip(skip)
                .Take(take)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateStatusAsync(Guid id, UmbfyFeedbackStatus status, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            int index = items.FindIndex(item => item.Id == id);
            if (index < 0)
            {
                throw new KeyNotFoundException($"Feedback submission '{id}' was not found.");
            }

            items[index] = items[index].WithStatus(status);
            await WriteUnlockedAsync(items, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }


    public async Task UpdateAsync(UmbfyFeedbackSubmission submission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            int index = items.FindIndex(item => item.Id == submission.Id);
            if (index < 0)
            {
                throw new KeyNotFoundException($"Feedback submission '{submission.Id}' was not found.");
            }

            items[index] = submission;
            await WriteUnlockedAsync(items, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UmbfyFeedbackSubmission>> ListPendingSyncAsync(
        DateTimeOffset utcNow,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (take < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(take));
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return items
                .Where(item =>
                    item.Status is UmbfyFeedbackStatus.Queued or UmbfyFeedbackStatus.Failed
                    && (item.NextRetryUtc is null || item.NextRetryUtc <= utcNow))
                .OrderBy(item => item.CreatedUtc)
                .Take(take)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ReplaceAttachmentsAsync(
        Guid id,
        IReadOnlyList<UmbfyFeedbackAttachmentMetadata> attachments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attachments);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyFeedbackSubmission> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            int index = items.FindIndex(item => item.Id == id);
            if (index < 0)
            {
                throw new KeyNotFoundException($"Feedback submission '{id}' was not found.");
            }

            items[index] = items[index].WithAttachments(attachments);
            await WriteUnlockedAsync(items, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<UmbfyFeedbackSubmission>> ReadUnlockedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        await using FileStream stream = new(
            _filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        List<UmbfyFeedbackSubmission>? items = await JsonSerializer
            .DeserializeAsync<List<UmbfyFeedbackSubmission>>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return items ?? [];
    }

    private async Task WriteUnlockedAsync(List<UmbfyFeedbackSubmission> items, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = _filePath + ".tmp";
        await using (FileStream stream = new(
            tempPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            await JsonSerializer.SerializeAsync(stream, items, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        File.Copy(tempPath, _filePath, overwrite: true);
        File.Delete(tempPath);
    }
}
