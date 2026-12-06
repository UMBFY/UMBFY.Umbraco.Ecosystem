using System.Reflection;
using System.Xml.Linq;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests;

/// <summary>PR A: package identity and dependency-boundary smoke without a live host.</summary>
public sealed class OpenAiPackageBoundaryTests
{
    [Fact]
    public void OpenAiAssembly_ReferencesAbstractions_NotContentStudioCore()
    {
        Assembly openai = typeof(OpenAiProviderConstants).Assembly;
        string[] referenced = openai.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

        Assert.Contains("UMBFY.Umbraco.ContentStudio.AI.Abstractions", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.ContentStudio", referenced);
        Assert.DoesNotContain(referenced, name =>
            name.StartsWith("UMBFY.Umbraco.ContentStudio.AI.", StringComparison.Ordinal)
            && name is not "UMBFY.Umbraco.ContentStudio.AI.Abstractions"
            && name is not "UMBFY.Umbraco.ContentStudio.AI.OpenAI");
    }

    [Fact]
    public void ProjectFile_DeclaresIndependentPackageIdentity()
    {
        string csproj = LocateOpenAiCsproj();
        XDocument doc = XDocument.Load(csproj);
        string? packageId = doc.Descendants("PackageId").Select(e => e.Value).FirstOrDefault()
            ?? doc.Descendants("AssemblyName").Select(e => e.Value).FirstOrDefault();
        string? version = doc.Descendants("Version").Select(e => e.Value).FirstOrDefault()
            ?? doc.Descendants("VersionPrefix").Select(e => e.Value).FirstOrDefault();

        Assert.Equal("UMBFY.Umbraco.ContentStudio.AI.OpenAI", packageId);
        Assert.Equal("0.1.0", version);

        bool referencesCore = doc.Descendants("ProjectReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .Any(include => include.Contains("UMBFY.Umbraco.ContentStudio.csproj", StringComparison.Ordinal)
                            && !include.Contains("AI.Abstractions", StringComparison.Ordinal)
                            && !include.Contains("AI.OpenAI", StringComparison.Ordinal));
        Assert.False(referencesCore);
    }

    [Fact]
    public void Provider_DoesNotAdvertiseUnimplementedAuthModes()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[]}""", System.Text.Encoding.UTF8, "application/json"),
            }));

        AiProviderDescriptor descriptor = provider.GetDescriptor();
        Assert.All(descriptor.AuthenticationModes, mode =>
            Assert.True(
                mode is AiAuthenticationMode.ApiKeyHeader
                    or AiAuthenticationMode.BearerToken
                    or AiAuthenticationMode.OAuthAuthorizationCodePkce,
                $"Unexpected mode {mode}"));
        Assert.Contains(AiAuthenticationMode.OAuthAuthorizationCodePkce, descriptor.AuthenticationModes);
        Assert.DoesNotContain(AiAuthenticationMode.ManagedIdentity, descriptor.AuthenticationModes);
    }

    private static string LocateOpenAiCsproj()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir,
                "src",
                "Extensions",
                "ContentStudio",
                "UMBFY.Umbraco.ContentStudio.AI.OpenAI",
                "UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj");
            if (File.Exists(candidate))
                return candidate;

            // Walk up from bin/Debug/net10.0 → package → ContentStudio → …
            string sibling = Path.GetFullPath(Path.Combine(
                dir,
                "..",
                "..",
                "..",
                "..",
                "UMBFY.Umbraco.ContentStudio.AI.OpenAI",
                "UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj"));
            if (File.Exists(sibling))
                return sibling;

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new FileNotFoundException("Could not locate UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj from test base directory.");
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
