using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class WorkflowProcessorTests
{
    [Fact]
    public void Worker_IsDisabledByDefault_AndRequiresExplicitValidSiteAllowlist()
    {
        string path = WorkflowProcessorSettings.Path;
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        var values = new Dictionary<string, string?>
        {
            [path + ":SiteRootKeys:0"] = first.ToString(),
            [path + ":SiteRootKeys:1"] = second.ToString(),
        };
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":Enabled"] = "true";
        Assert.Equal(new[] { first, second }, WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":SiteRootKeys:1"] = first.ToString();
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":SiteRootKeys:1"] = Guid.Empty.ToString();
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":SiteRootKeys:1"] = "not-a-guid";
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":SiteRootKeys:1"] = second.ToString();
        config[path + ":Enabled"] = "false";
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        config[path + ":Enabled"] = "yes";
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
    }

    [Fact]
    public void Worker_RejectsMissingOrOverLimitAllowlist()
    {
        string path = WorkflowProcessorSettings.Path;
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [path + ":Enabled"] = "true",
        }).Build();
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
        for (int i = 0; i < WorkflowProcessorSettings.MaxSites; i++)
            config[path + ":SiteRootKeys:" + i] = Guid.NewGuid().ToString();
        Assert.Equal(WorkflowProcessorSettings.MaxSites, WorkflowProcessorSettings.ReadEnabledSites(config).Count);
        config[path + ":SiteRootKeys:" + WorkflowProcessorSettings.MaxSites] = Guid.NewGuid().ToString();
        Assert.Empty(WorkflowProcessorSettings.ReadEnabledSites(config));
    }

    [Fact]
    public void ExecutorRegistry_DistinguishesDeclarationFromExecution_AndRejectsUnknownOrDuplicateAliases()
    {
        var catalog = new WorkflowActionCatalog([new TestDescriptor()]);
        var absent = new WorkflowMetadataExecutors(catalog, []);
        Assert.False(absent.HasAny);
        Assert.False(absent.CanExecute("test-action"));
        var context = new WorkflowStepContext(Guid.NewGuid(), Guid.NewGuid(), "test-action", 1, 1);
        Assert.Throws<InvalidOperationException>(() => absent.Execute(context));

        var registry = new WorkflowMetadataExecutors(catalog, [new Executor("test-action")]);
        Assert.True(registry.HasAny);
        Assert.True(registry.CanExecute("test-action"));
        Assert.False(registry.CanExecute("foreign-action"));
        Assert.Equal(WorkflowStepOutcome.Succeeded, registry.Execute(context));
        Assert.Throws<InvalidOperationException>(() => new WorkflowMetadataExecutors(catalog, [new Executor("foreign-action")]));
        Assert.Throws<InvalidOperationException>(() => new WorkflowMetadataExecutors(catalog, [new Executor("test-action"), new Executor("test-action")]));
    }

    [Fact]
    public void LeadAutomation_RequiresBothSiteOptIns_AndDoesNotCopyMessage()
    {
        Guid root = Guid.NewGuid(), name = Guid.NewGuid(), email = Guid.NewGuid(), phone = Guid.NewGuid(), message = Guid.NewGuid();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{WorkflowProcessorSettings.Path}:SiteRootKeys:0"] = root.ToString("D"),
            [$"{WorkflowLeadPolicy.Path}:{root:D}:Enabled"] = "true",
        }).Build();
        var automation = new WorkflowLeadAutomation(config);
        Assert.Null(automation.GetPolicy(root));
        config[WorkflowProcessorSettings.Path + ":Enabled"] = "true";
        Assert.Null(automation.GetPolicy(Guid.NewGuid()));
        var policy = Assert.IsType<WorkflowLeadPolicy>(automation.GetPolicy(root));
        var action = new WorkflowAction(Guid.NewGuid(), WorkflowLeadPolicy.Alias, [
            new("name", name), new("email", email), new("telephone", phone), new("message", message),
        ]);
        var fields = new UMBFY.Umbraco.Inqivo.Domain.Submissions.SubmissionFieldInput[]
        {
            new(name, ["Sample"]), new(email, ["visitor@example.invalid"]), new(phone, ["123"]), new(message, ["Do not copy"]),
        };
        var values = Assert.IsType<WorkflowLeadValues>(policy.ReadValues(action, fields));
        Assert.Equal("Sample", values.Name);
        Assert.Equal("visitor@example.invalid", values.Email);
        Assert.Equal("123", values.Telephone);
        Assert.DoesNotContain("Sample", values.ToString(), StringComparison.Ordinal);
        Assert.Null(policy.ReadValues(action, [new(name, [new string('x', 201)])]));
        Assert.Null(policy.ReadValues(action, [new(email, ["visitor@example.invalid"])]));
        config[$"{WorkflowLeadPolicy.Path}:{root:D}:Enabled"] = "yes";
        Assert.Null(automation.GetPolicy(root));
    }

    private sealed class TestDescriptor : IWorkflowActionProvider
    {
        public WorkflowActionDescriptor Descriptor => new("test-action", []);
    }

    private sealed class Executor(string alias) : IWorkflowMetadataExecutor
    {
        public string ProviderAlias => alias;
        public WorkflowStepOutcome Execute(WorkflowStepContext context) => WorkflowStepOutcome.Succeeded;
    }
}
