using UMBFY.Umbraco.PropertyRules.Api.Models;

namespace UMBFY.Umbraco.PropertyRules.Services;

/// <summary>Exports and imports rules as a portable, versioned JSON payload.</summary>
public interface IRuleTransferService
{
    /// <summary>
    /// Exports rules. With no arguments, exports everything; with
    /// <paramref name="contentTypeKey"/>, one content type's; with <paramref name="ruleId"/>,
    /// a single rule.
    /// </summary>
    Task<RuleExportModel> ExportAsync(
        Guid? contentTypeKey = null,
        Guid? ruleId = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports rules, or reports what an import would do when
    /// <see cref="RuleImportRequestModel.DryRun"/> is set.
    /// </summary>
    Task<RuleImportResultModel> ImportAsync(
        RuleImportRequestModel request,
        string? actor,
        CancellationToken cancellationToken = default);
}
