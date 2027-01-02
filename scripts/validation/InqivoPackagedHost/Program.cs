using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Razor.Hosting;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["ValidationKeyRing"]
        ?? throw new InvalidOperationException("Private disposable key ring is required.")))
    .SetApplicationName("InqivoPackagedHostValidation");
builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();
WebApplication app = builder.Build();
await app.BootUmbracoAsync();

// Only this throwaway loopback host has this endpoint. No package adds it.
app.MapGet("/install-check", (IRuntimeState runtime, IUmbracoVersion umbraco,
    IUmbfyPackageRegistry packages, IViewComponentDescriptorCollectionProvider views,
    IEnumerable<IHostedService> hostedServices) =>
{
    var form = views.ViewComponents.Items.SingleOrDefault(v => v.ShortName == "InqivoForm");
    // U18 reports Run before its unattended package migrations/cache rebuild finishes.
    // Match the migration-host test's readiness barrier before seeding or stopping the host.
    Task? migrations = hostedServices.OfType<BackgroundService>()
        .SingleOrDefault(s => s.GetType().Name == "UnattendedUpgradeBackgroundService")?.ExecuteTask;
    return new
    {
        MigrationsReady = migrations is null || migrations.IsCompletedSuccessfully,
        Level = runtime.Level.ToString(),
        Umbraco = umbraco.Version.ToString(),
        Inqivo = packages.GetById("UMBFY.Umbraco.Inqivo")?.Version,
        Packages = packages.GetAll().Select(p => p.Id).Order().ToArray(),
        FormComponent = form is not null,
        CompiledFormView = form?.TypeInfo.Assembly.GetCustomAttributes<RazorCompiledItemAttribute>()
            .Any(v => v.Identifier == "/Views/Shared/Components/InqivoForm/Default.cshtml") == true,
    };
});

app.UseUmbraco()
    .WithMiddleware(u => { u.UseBackOffice(); u.UseWebsite(); })
    .WithEndpoints(u => { u.UseBackOfficeEndpoints(); u.UseWebsiteEndpoints(); });
await app.RunAsync();
