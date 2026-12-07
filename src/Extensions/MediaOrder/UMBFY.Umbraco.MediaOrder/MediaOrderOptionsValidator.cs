using Microsoft.Extensions.Options;

namespace UMBFY.Umbraco.MediaOrder;

public sealed class MediaOrderOptionsValidator : IValidateOptions<MediaOrderOptions>
{
    public ValidateOptionsResult Validate(string? name, MediaOrderOptions options)
    {
        List<string> failures = [];

        if (!MediaOrderSortField.IsAllowed(options.DefaultSortField))
        {
            failures.Add(
                $"{nameof(MediaOrderOptions.DefaultSortField)} must be one of: {string.Join(", ", MediaOrderSortField.All)}.");
        }

        if (!MediaOrderSortDirection.IsAllowed(options.DefaultSortDirection))
        {
            failures.Add(
                $"{nameof(MediaOrderOptions.DefaultSortDirection)} must be one of: {string.Join(", ", MediaOrderSortDirection.All)}.");
        }

        if (options.MaxPageSize is < 1 or > 200)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxPageSize)} must be between 1 and 200.");
        }

        if (options.MaxBatchSize is < 1 or > 500)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxBatchSize)} must be between 1 and 500.");
        }

        if (options.HashingConcurrency is < 1 or > 8)
        {
            failures.Add($"{nameof(MediaOrderOptions.HashingConcurrency)} must be between 1 and 8.");
        }

        if (options.MaxIndexedFileSizeBytes < 0)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxIndexedFileSizeBytes)} must be zero or greater.");
        }

        if (options.LargeFileThresholdBytes < 0)
        {
            failures.Add($"{nameof(MediaOrderOptions.LargeFileThresholdBytes)} must be zero or greater.");
        }

        if (options.IndexBatchSize is < 1 or > 500)
        {
            failures.Add($"{nameof(MediaOrderOptions.IndexBatchSize)} must be between 1 and 500.");
        }

        if (options.MaxImportFiles is < 1 or > 10000)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxImportFiles)} must be between 1 and 10000.");
        }

        if (options.MaxImportFolders is < 1 or > 5000)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxImportFolders)} must be between 1 and 5000.");
        }

        if (options.MaxImportDepth is < 1 or > 32)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxImportDepth)} must be between 1 and 32.");
        }

        if (options.ImportUploadConcurrency is < 1 or > 8)
        {
            failures.Add($"{nameof(MediaOrderOptions.ImportUploadConcurrency)} must be between 1 and 8.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
