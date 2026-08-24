using System.Reflection;

namespace UMBFY.Umbraco.Web;

internal static class CompiledUmbracoChannel
{
    public const string Default = "18";

    public static string Value
    {
        get
        {
            string? metadata = typeof(Program).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == "UmbracoChannel")
                ?.Value;

            return metadata is "17" or "18" ? metadata : Default;
        }
    }
}
