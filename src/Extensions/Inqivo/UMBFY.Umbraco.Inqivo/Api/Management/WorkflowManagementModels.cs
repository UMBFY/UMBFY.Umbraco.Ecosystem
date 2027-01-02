using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

public sealed record WorkflowFieldResponse(Guid Id, string Label, string Kind);
public sealed record WorkflowInputResponse(string Name, bool Required, IReadOnlyList<string> AllowedKinds);
public sealed record WorkflowProviderResponse(string Alias, IReadOnlyList<WorkflowInputResponse> Inputs);
public sealed record WorkflowBindingModel(string Name, Guid FieldId);
public sealed record WorkflowActionModel(Guid Id, string ProviderAlias, IReadOnlyList<WorkflowBindingModel> Bindings);
public sealed record WorkflowDesignerResponse(Guid FormId, Guid SiteRootKey, bool Archived, Guid? FormVersionId,
    int? FormVersionNumber, int LatestWorkflowVersion, Guid? LatestWorkflowFormVersionId, bool HasCurrentConfiguration,
    bool CanManage, IReadOnlyList<WorkflowFieldResponse> Fields, IReadOnlyList<WorkflowProviderResponse> Providers,
    IReadOnlyList<WorkflowActionModel> Actions, bool DeliveryEnabled, bool LeadAutomationEnabled = false, bool WebhookDeliveryEnabled = false,
    bool ConfigurationLocked = false, bool PaidActionsRestricted = false);
public sealed record PublishWorkflowRequest(Guid FormVersionId, int ExpectedWorkflowVersion, IReadOnlyList<WorkflowActionModel> Actions);
public sealed record WorkflowVersionResponse(Guid Id, Guid FormVersionId, int VersionNumber);

internal static class WorkflowManagementMapper
{
    private static readonly JsonSerializerOptions RequestOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 10,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    internal static WorkflowDesignerResponse Designer(WorkflowDesignerView view)
    {
        WorkflowDesignerSnapshot snapshot = view.Snapshot;
        return new(snapshot.FormId, snapshot.SiteRootKey, snapshot.Archived, snapshot.FormVersionId, snapshot.FormVersionNumber,
            snapshot.LatestWorkflowVersion, snapshot.LatestWorkflowFormVersionId, snapshot.HasCurrentConfiguration, view.CanManage,
            snapshot.Fields.Select(field => new WorkflowFieldResponse(field.Id, field.Label, KindName(field.Kind))).ToArray(),
            snapshot.Providers.Select(provider => new WorkflowProviderResponse(provider.Alias,
                provider.Inputs.Select(input => new WorkflowInputResponse(input.Name, input.Required, input.AllowedKinds.Select(KindName).ToArray())).ToArray())).ToArray(),
            snapshot.Definition.Actions.Select(action => new WorkflowActionModel(action.Id, action.ProviderAlias,
                action.Bindings.Select(binding => new WorkflowBindingModel(binding.Name, binding.FieldId)).ToArray())).ToArray(),
            DeliveryEnabled: view.DeliveryEnabled, LeadAutomationEnabled: view.LeadAutomationEnabled, WebhookDeliveryEnabled: view.WebhookDeliveryEnabled,
            ConfigurationLocked: snapshot.ConfigurationLocked, PaidActionsRestricted: view.PaidActionsRestricted);
    }

    internal static WorkflowVersionResponse Version(WorkflowVersionSummary version) => new(version.Id, version.FormVersionId, version.VersionNumber);

    internal static bool TryParse(JsonElement body, out PublishWorkflowRequest? request, out WorkflowDefinition? definition)
    {
        request = null;
        definition = null;
        if (body.ValueKind != JsonValueKind.Object || !WorkflowDefinitionCodec.HasUniqueProperties(body))
            return false;
        try
        {
            PublishWorkflowRequest? parsed = body.Deserialize<PublishWorkflowRequest>(RequestOptions);
            if (parsed is null || parsed.FormVersionId == Guid.Empty || parsed.ExpectedWorkflowVersion < 0
                || parsed.Actions is null || parsed.Actions.Count > WorkflowDefinitionCodec.MaxActions
                || parsed.Actions.Any(action => action is null || action.Bindings is null || action.Bindings.Count > WorkflowDefinitionCodec.MaxBindings
                    || action.Bindings.Any(binding => binding is null)))
                return false;
            definition = new(parsed.Actions.Select(action => new WorkflowAction(action.Id, action.ProviderAlias,
                action.Bindings.Select(binding => new WorkflowFieldBinding(binding.Name, binding.FieldId)).ToArray())).ToArray());
            request = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string KindName(FormFieldKind kind) => JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());
}
