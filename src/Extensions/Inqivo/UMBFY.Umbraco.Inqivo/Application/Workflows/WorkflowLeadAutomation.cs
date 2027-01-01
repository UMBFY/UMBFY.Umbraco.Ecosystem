using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal sealed class WorkflowLeadAutomation(IConfiguration configuration)
{
    internal WorkflowLeadPolicy? GetPolicy(Guid root) =>
        WorkflowProcessorSettings.ReadEnabledSites(configuration).Contains(root)
            ? WorkflowLeadPolicy.Read(configuration, root) : null;
}
