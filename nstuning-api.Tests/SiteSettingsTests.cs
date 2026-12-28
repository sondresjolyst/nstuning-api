using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace nstuning_api.Tests;

/// <summary>The admin settings endpoints keep the company country an admin saves.</summary>
public class SiteSettingsTests : IClassFixture<BadRequestsTests.ApiFactory>
{
    private const string AdminEmail = "admin@nstuning.invalid";
    private const string AdminPassword = "Password1!";

    private readonly BadRequestsTests.ApiFactory _factory;

    public SiteSettingsTests(BadRequestsTests.ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_SavesCountry_AndReadsItBack()
    {
        var ct = TestContext.Current.CancellationToken;
        var client = await SignedInAsync();
        var settings = (await client.GetFromJsonAsync<JsonObject>("/api/settings", ct))!;
        settings["publicEmail"] = "post@nstuning.invalid";
        settings["addressCountry"] = "Norway";

        var put = await client.PutAsJsonAsync("/api/settings", settings, ct);
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync(ct));

        var saved = (await client.GetFromJsonAsync<JsonObject>("/api/settings", ct))!;
        Assert.Equal("Norway", (string?)saved["addressCountry"]);
    }

    private async Task<HttpClient> SignedInAsync()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = AdminPassword }, TestContext.Current.CancellationToken);
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<TokenResponse>(TestContext.Current.CancellationToken))!.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private sealed record TokenResponse(string Token);
}
