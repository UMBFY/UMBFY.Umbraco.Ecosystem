WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string channel = builder.Configuration["UMBFY_UMBRACO_CHANNEL"] ?? "18";
if (channel is not ("17" or "18"))
{
    throw new InvalidOperationException($"UMBFY_UMBRACO_CHANNEL must be 17 or 18, got '{channel}'.");
}

builder.Configuration.AddJsonFile($"appsettings.Umbraco{channel}.json", optional: false, reloadOnChange: true);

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
