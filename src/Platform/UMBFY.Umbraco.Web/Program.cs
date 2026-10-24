using UMBFY.Umbraco.Web;
using Umbraco.Cms.Core.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Umbraco package version is compile-time (UmbracoChannel MSBuild property).
string channel = CompiledUmbracoChannel.Value;
string? requested = builder.Configuration["UMBFY_UMBRACO_CHANNEL"];
if (!string.IsNullOrWhiteSpace(requested) && requested != channel)
{
    Console.WriteLine(
        $"[UMBFY] UMBFY_UMBRACO_CHANNEL={requested} ignored; this build is Umbraco {channel}. Use: .\\scripts\\Run-ValidationHost.ps1 -Channel {requested}");
}

builder.Configuration.AddJsonFile($"appsettings.Umbraco{channel}.json", optional: true, reloadOnChange: true);
builder.Configuration.AddJsonFile($"appsettings.Umbraco{channel}.local.json", optional: true, reloadOnChange: true);
CiDisposableConfiguration.Apply(builder);
ChannelConnectionStrings.EnsureDefaults(builder.Configuration, channel);

string? connectionString = builder.Configuration.GetConnectionString("umbracoDbDSN");
string? providerName = builder.Configuration[ChannelConnectionStrings.ProviderConfigurationKey];
if (ChannelConnectionStrings.IsSqlite(connectionString, providerName))
{
    UmbracoSqlitePath.EnsureParentDirectory(builder.Environment.ContentRootPath, connectionString);
}

Console.WriteLine(
    $"[UMBFY] Umbraco {channel} → {ChannelConnectionStrings.DescribeConnection(connectionString, providerName, channel)}");
if (CiDisposableConfiguration.IsEnabled)
{
    Console.WriteLine("[UMBFY] CI boot starting.");
    Console.Out.Flush();
}

builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddWebsite()
    .AddComposers()
    .Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();
if (CiDisposableConfiguration.IsEnabled)
{
    IRuntimeState runtime = app.Services.GetRequiredService<IRuntimeState>();
    Console.WriteLine($"[UMBFY] CI runtime {runtime.Level}.");
    if (runtime.BootFailedException is not null)
    {
        Console.WriteLine("[UMBFY] CI boot exception: " + runtime.BootFailedException);
    }

    Console.Out.Flush();
}

app.UseUmbraco()
    .WithMiddleware(u =>
    {
        u.UseBackOffice();
        u.UseWebsite();
    })
    .WithEndpoints(u =>
    {
        u.UseBackOfficeEndpoints();
        u.UseWebsiteEndpoints();
    });

await app.RunAsync();

public partial class Program;
