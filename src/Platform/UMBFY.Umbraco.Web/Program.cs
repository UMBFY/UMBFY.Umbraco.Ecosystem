using UMBFY.Umbraco.Web;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Connection strings must follow the restored Umbraco binaries. An env-only switch
// can boot 17 against the 18 SQLite file and fail on migrations.
string channel = CompiledUmbracoChannel.Value;
string? requested = builder.Configuration["UMBFY_UMBRACO_CHANNEL"];
if (!string.IsNullOrWhiteSpace(requested) && requested != channel)
{
    Console.WriteLine(
        $"[UMBFY] UMBFY_UMBRACO_CHANNEL={requested} ignored; this build is Umbraco {channel}. Restore with -p:UmbracoChannel={requested}.");
}

builder.Configuration.AddJsonFile($"appsettings.Umbraco{channel}.json", optional: false, reloadOnChange: true);
// Re-apply channel DSN last so the installer cannot permanently win by writing appsettings.json.
ChannelConnectionStrings.Apply(builder.Configuration, builder.Environment.ContentRootPath, channel);
UmbracoSqlitePath.EnsureParentDirectory(
    builder.Environment.ContentRootPath,
    builder.Configuration.GetConnectionString("umbracoDbDSN"));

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
