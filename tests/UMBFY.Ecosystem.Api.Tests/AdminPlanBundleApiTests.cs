using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// Composing a bundle: the rules that keep "what did this customer buy" answerable.
/// </summary>
[Collection(AdminApiTestCollection.Name)]
public sealed class AdminPlanBundleApiTests
{
    private readonly AdminApiFactory _factory;

    public AdminPlanBundleApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task A_plan_can_include_other_plans_and_list_them()
    {
        using HttpClient authed = await AuthedAsync();
        Guid suite = await CreatePlanAsync(authed, "Suite");
        Guid starterKit = await CreatePlanAsync(authed, "StarterKit");
        Guid mediaOrder = await CreatePlanAsync(authed, "MediaOrder");

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(authed, suite, starterKit)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(authed, suite, mediaOrder)).StatusCode);

        using JsonDocument doc = await GetBundleAsync(authed, suite);
        Assert.Equal(2, doc.RootElement.GetProperty("contents").GetArrayLength());
        Assert.All(
            doc.RootElement.GetProperty("contents").EnumerateArray(),
            e => Assert.True(e.GetProperty("deliverable").GetBoolean()));
    }

    [Fact]
    public async Task A_plan_cannot_include_itself()
    {
        using HttpClient authed = await AuthedAsync();
        Guid plan = await CreatePlanAsync(authed, "Suite");

        using HttpResponseMessage response = await AddAsync(authed, plan, plan);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("cannot include itself", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Bundles_cannot_contain_bundles()
    {
        using HttpClient authed = await AuthedAsync();
        Guid outer = await CreatePlanAsync(authed, "Outer");
        Guid inner = await CreatePlanAsync(authed, "Inner");
        Guid leaf = await CreatePlanAsync(authed, "Leaf");

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(authed, inner, leaf)).StatusCode);

        // Bundles are flat so that what a customer bought stays a list rather than a graph walk.
        using HttpResponseMessage nested = await AddAsync(authed, outer, inner);
        Assert.Equal(HttpStatusCode.BadRequest, nested.StatusCode);

        // And from the other end: a plan already inside one must not become a bundle itself.
        using HttpResponseMessage reverse = await AddAsync(authed, leaf, outer);
        Assert.Equal(HttpStatusCode.BadRequest, reverse.StatusCode);
    }

    [Fact]
    public async Task Adding_the_same_plan_twice_is_harmless()
    {
        using HttpClient authed = await AuthedAsync();
        Guid suite = await CreatePlanAsync(authed, "Suite");
        Guid included = await CreatePlanAsync(authed, "Included");

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(authed, suite, included)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(authed, suite, included)).StatusCode);

        // Listing a plan twice would hand over the same entitlement twice and double the places
        // the customer is charged for.
        using JsonDocument doc = await GetBundleAsync(authed, suite);
        Assert.Equal(1, doc.RootElement.GetProperty("contents").GetArrayLength());
    }

    [Fact]
    public async Task Removing_an_included_plan_leaves_the_bundle_without_it()
    {
        using HttpClient authed = await AuthedAsync();
        Guid suite = await CreatePlanAsync(authed, "Suite");
        Guid included = await CreatePlanAsync(authed, "Included");
        await AddAsync(authed, suite, included);

        using HttpResponseMessage removed = await authed.DeleteAsync(
            new Uri($"/api/admin/v1/plans/{suite:D}/bundle/items/{included:D}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        using JsonDocument doc = await GetBundleAsync(authed, suite);
        Assert.Equal(0, doc.RootElement.GetProperty("contents").GetArrayLength());
    }

    [Fact]
    public async Task Composing_a_bundle_requires_authentication()
    {
        using HttpClient anonymous = _factory.CreateClient();

        using HttpResponseMessage response = await anonymous.PostAsJsonAsync(
            $"/api/admin/v1/plans/{Guid.NewGuid():D}/bundle/items",
            new { includedPlanId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient authed, Guid bundlePlanId, Guid includedPlanId) =>
        authed.PostAsJsonAsync($"/api/admin/v1/plans/{bundlePlanId:D}/bundle/items", new { includedPlanId });

    private static async Task<JsonDocument> GetBundleAsync(HttpClient authed, Guid planId)
    {
        using HttpResponseMessage response = await authed.GetAsync(
            new Uri($"/api/admin/v1/plans/{planId:D}/bundle", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    /// <summary>An active plan on an active product, through the quick-setup the operator uses.</summary>
    private static async Task<Guid> CreatePlanAsync(HttpClient authed, string label)
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Bundle {label} {suffix}",
                planName = "Pro",
                installationLimit = 1,
                invoicedOrInternal = true,
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("planId").GetGuid();
    }

    private async Task<HttpClient> AuthedAsync()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email = AdminOperatorSeeder.DemoEmail, password = AdminOperatorSeeder.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        string token = doc.RootElement.GetProperty("accessToken").GetString()!;

        HttpClient authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return authed;
    }
}
