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

        if (options.MaxPageSize is < 1 or > 100)
        {
            failures.Add($"{nameof(MediaOrderOptions.MaxPageSize)} must be between 1 and 100.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
