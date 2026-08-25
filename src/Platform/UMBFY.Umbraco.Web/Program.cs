using UMBFY.Umbraco.Web;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Umbraco package version is compile-time (UmbracoChannel MSBuild property).
// Connection strings are also compile-time channel defaults in code — not editable JSON —
// so the installer cannot wipe the DSN and break the next boot.
string channel = CompiledUmbracoChannel.Value;
string? requested = builder.Configuration["UMBFY_UMBRACO_CHANNEL"];
if (!string.IsNullOrWhiteSpace(requested) && requested != channel)
{
    Console.WriteLine(
        $"[UMBFY] UMBFY_UMBRACO_CHANNEL={requested} ignored; this build is Umbraco {channel}. Use: .\\scripts\\Run-ValidationHost.ps1 -Channel {requested}");
}

builder.Configuration.AddJsonFile($"appsettings.Umbraco{channel}.json", optional: true, reloadOnChange: true);
ChannelConnectionStrings.Apply(builder.Configuration, channel);
UmbracoSqlitePath.EnsureParentDirectory(
    builder.Environment.ContentRootPath,
    builder.Configuration.GetConnectionString("umbracoDbDSN"));

Console.WriteLine(
    $"[UMBFY] Umbraco {channel} → {ChannelConnectionStrings.DatabaseFileName(channel)}");

builder.CreateUmbracoBuilder()
    .AddBackOffice()
    .AddWebsite()
    .AddComposers()
    .Build();

WebApplication app = builder.Build();

await app.BootUmbracoAsync();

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
