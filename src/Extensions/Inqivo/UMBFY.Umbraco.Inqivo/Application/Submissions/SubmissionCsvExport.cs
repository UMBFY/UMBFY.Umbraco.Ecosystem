using System.Globalization;
using System.Text;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Submissions;

internal sealed record SubmissionExportQuery(Guid FormId, DateOnly? From, DateOnly? Before)
{
    internal bool IsValid => new InboxQuery(1, 1, FormId, From, Before).IsValid;
}

internal interface ISubmissionExportStore
{
    FormPage<InboxSummary> SelectForExport(FormSiteAccess access, SubmissionExportQuery query);
    FormResult<InboxDetail> Detail(FormSiteAccess access, Guid id);
}

internal enum SubmissionExportStatus { Success, Forbidden, Invalid, TooLarge, Unavailable }

internal sealed record SubmissionExportResult(SubmissionExportStatus Status, byte[]? Content = null)
{
    public override string ToString() => nameof(SubmissionExportResult);
}

internal sealed class SubmissionCsvExport(ISubmissionExportAccessResolver accessResolver, ISubmissionExportStore store)
{
    internal const int MaxSubmissions = 1_000;
    internal const int MaxBytes = 10 * 1024 * 1024;

    public async Task<SubmissionExportResult> ExportAsync(Guid root, SubmissionExportQuery query, CancellationToken ct)
    {
        var access = await accessResolver.ResolveExportAsync(root, ct).ConfigureAwait(false);
        if (access is null || root == Guid.Empty || access.SiteRootKey != root || access.ActorKey == Guid.Empty)
            return new(SubmissionExportStatus.Forbidden);
        if (!query.IsValid)
            return new(SubmissionExportStatus.Invalid);

        ct.ThrowIfCancellationRequested();
        var selection = store.SelectForExport(access, query);
        var items = selection.Items.ToArray();
        if (selection.Total > MaxSubmissions || items.Length > MaxSubmissions)
            return new(SubmissionExportStatus.TooLarge);
        // Refuse a partial or inconsistent selection rather than silently dropping rows.
        if (items.Length != selection.Total || items.Select(item => item.Id).Distinct().Count() != items.Length
            || items.Any(item => item.Id == Guid.Empty || item.FormId != query.FormId
                || (query.From is { } from && DateOnly.FromDateTime(item.AcceptedUtc) < from)
                || (query.Before is { } before && DateOnly.FromDateTime(item.AcceptedUtc) >= before)))
            return new(SubmissionExportStatus.Unavailable);

        using var csv = new SubmissionCsvWriter(MaxBytes);
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            var result = store.Detail(access, item.Id);
            if (result.Status != FormOperationStatus.Success || result.Value is not { } detail || detail.Summary != item)
                return new(SubmissionExportStatus.Unavailable);
            try
            {
                if (!csv.TryAppend(detail))
                    return new(SubmissionExportStatus.TooLarge);
            }
            catch (EncoderFallbackException)
            {
                return new(SubmissionExportStatus.Unavailable);
            }
        }

        // Reauthorize the same actor and site after reading; never return a partial file upon revocation.
        var current = await accessResolver.ResolveExportAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (current is null || current.SiteRootKey != root || current.ActorKey != access.ActorKey)
            return new(SubmissionExportStatus.Forbidden);

        return new(SubmissionExportStatus.Success, csv.ToArray());
    }
}

/// <summary>A bounded, UTF-8, RFC 4180-quoted export; every cell (including labels) is spreadsheet-safe.</summary>
internal sealed class SubmissionCsvWriter : IDisposable
{
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
    private readonly MemoryStream _stream = new();
    private readonly int _maxBytes;
    private bool _overflow;

    internal SubmissionCsvWriter(int maxBytes)
    {
        _maxBytes = maxBytes;
        _stream.Write(Utf8.GetPreamble());
        _overflow = _stream.Length > _maxBytes;
        WriteRow(["Submission ID", "Form ID", "Published form name", "Version", "Version ID", "Received UTC",
            "Field ID", "Original field label", "Field kind", "Value number", "Value", "Consent granted", "Original consent text"]);
    }

    internal bool TryAppend(InboxDetail detail)
    {
        if (_overflow)
            return false;

        var summary = detail.Summary;
        var consents = detail.Consents.ToDictionary(consent => consent.FieldId);
        // Long format keeps historical labels, empty fields and each individual choice without ambiguous joins.
        foreach (var field in detail.Fields)
        {
            consents.TryGetValue(field.FieldId, out var consent);
            int count = Math.Max(1, field.Values.Count);
            for (int index = 0; index < count; index++)
            {
                string value = index < field.Values.Count ? field.Values[index] : string.Empty;
                WriteRow([summary.Id.ToString("D"), summary.FormId.ToString("D"), summary.FormName,
                    summary.VersionNumber.ToString(CultureInfo.InvariantCulture), summary.FormVersionId.ToString("D"),
                    summary.AcceptedUtc.ToString("O", CultureInfo.InvariantCulture), field.FieldId.ToString("D"), field.Label, field.Kind,
                    index < field.Values.Count ? (index + 1).ToString(CultureInfo.InvariantCulture) : string.Empty, value,
                    consent is null ? string.Empty : consent.Granted ? "true" : "false", consent?.HelpText ?? string.Empty]);
                if (_overflow)
                    return false;
            }
        }
        return !_overflow;
    }

    internal byte[] ToArray()
    {
        if (_overflow) throw new InvalidOperationException("CSV exceeds export limit.");
        return _stream.ToArray();
    }

    private void WriteRow(IEnumerable<string> cells)
    {
        if (_overflow)
            return;
        string row = string.Join(",", cells.Select(EscapeCell)) + "\r\n";
        if (Utf8.GetByteCount(row) > _maxBytes - _stream.Length)
        {
            _overflow = true;
            return;
        }
        _stream.Write(Utf8.GetBytes(row));
    }

    internal static string EscapeCell(string value)
    {
        // Quoting alone does not prevent spreadsheets from executing formulas. Conservatively
        // neutralize formula prefixes, leading whitespace/control/format characters and fullwidth variants.
        if (value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsControl(value[0])
            || char.GetUnicodeCategory(value[0]) == UnicodeCategory.Format
            || value[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    public void Dispose() => _stream.Dispose();
}
