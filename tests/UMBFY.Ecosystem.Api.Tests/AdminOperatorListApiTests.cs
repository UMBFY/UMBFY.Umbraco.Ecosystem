using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// The operator list behind the assignee picker.
/// </summary>
/// <remarks>
/// Assigning a ticket used to mean pasting an operator's GUID, so the screen could not show who had
/// anything. This list is what lets a ticket be handed to a named colleague instead.
/// </remarks>
[Collection(AdminApiTestCollection.Name)]
public sealed class AdminOperatorListApiTests
{
    private readonly AdminApiFactory _factory;

    public AdminOperatorListApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Operators_are_listed_as_people_with_a_role()
    {
        using HttpClient authed = await AuthedAsync();

        using HttpResponseMessage response = await authed.GetAsync(
            new Uri("/api/admin/v1/operators", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement first = doc.RootElement.EnumerateArray().First();

        // The three things the picker shows. A name without a role does not say whether the right
        // kind of person is holding a ticket.
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("displayName").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("role").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(first.GetProperty("email").GetString()));
        Assert.True(first.TryGetProperty("assignable", out _));
    }

    [Fact]
    public async Task No_password_material_is_exposed()
    {
        using HttpClient authed = await AuthedAsync();

        using HttpResponseMessage response = await authed.GetAsync(
            new Uri("/api/admin/v1/operators", UriKind.Relative));
        string body = await response.Content.ReadAsStringAsync();

        // The operator record carries a password hash, salt and security stamp. A list built for a
        // dropdown must never carry them out of the API.
        foreach (string forbidden in new[] { "passwordHash", "passwordSalt", "securityStamp" })
        {
            Assert.DoesNotContain(forbidden, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task The_list_needs_an_operator_token()
    {
        using HttpClient anonymous = _factory.CreateClient();

        using HttpResponseMessage response = await anonymous.GetAsync(
            new Uri("/api/admin/v1/operators", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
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
