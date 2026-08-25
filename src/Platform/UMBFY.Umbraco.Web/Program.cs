using UMBFY.Umbraco.Web;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Umbraco package version is compile-time (UmbracoChannel MSBuild property).
// Connection strings come from appsettings.Umbraco{channel}.json and are re-applied last
// so the installer cannot permanently overwrite them via appsettings.json.
string channel = CompiledUmbracoChannel.Value;
string? requested = builder.Configuration["UMBFY_UMBRACO_CHANNEL"];
if (!string.IsNullOrWhiteSpace(requested) && requested != channel)
{
    Console.WriteLine(
        $"[UMBFY] UMBFY_UMBRACO_CHANNEL={requested} ignored; this build is Umbraco {channel}. Use: .\\scripts\\Run-ValidationHost.ps1 -Channel {requested}");
}

string channelSettings = $"appsettings.Umbraco{channel}.json";
builder.Configuration.AddJsonFile(channelSettings, optional: false, reloadOnChange: true);
ChannelConnectionStrings.Apply(builder.Configuration, builder.Environment.ContentRootPath, channel);

string? connectionString = builder.Configuration.GetConnectionString("umbracoDbDSN");
UmbracoSqlitePath.EnsureParentDirectory(builder.Environment.ContentRootPath, connectionString);

Console.WriteLine($"[UMBFY] Umbraco {channel} using {channelSettings}");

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
