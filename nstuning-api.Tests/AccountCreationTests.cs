using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using nstuning_api.Models;
using SjolystInnovation.AppKit.Auth;
using Xunit;

namespace nstuning_api.Tests;

/// <summary>
/// Nobody can create an account on their own. An admin invites a person, who chooses a password with the
/// emailed code and then signs in.
/// </summary>
public sealed class AccountCreationTests : IClassFixture<BadRequestsTests.ApiFactory>, IAsyncDisposable
{
    private const string AdminEmail = "admin@nstuning.invalid";
    private const string AdminPassword = "Password1!";

    private readonly WebApplicationFactory<Program> _factory;
    private readonly CapturingAuthEmails _emails = new();

    public AccountCreationTests(BadRequestsTests.ApiFactory factory) =>
        _factory = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthEmails<User>>();
            services.AddSingleton<IAuthEmails<User>>(_emails);
        }));

    /// <summary>Stops the host this test built. xUnit owns the shared fixture and disposes it.</summary>
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Register_IsGone()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            userName = "someone",
            email = "someone@nstuning.invalid",
            firstName = "Some",
            lastName = "One",
            password = "Password1!",
        }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task InvitedUser_SetsPassword_AndSignsIn()
    {
        var ct = TestContext.Current.CancellationToken;
        const string email = "invited@nstuning.invalid";
        const string password = "Invited1!pass";
        var admin = await SignedInAsync();

        var invite = await admin.PostAsJsonAsync("/api/users/invite", new
        {
            email,
            firstName = "Invited",
            lastName = "Person",
            role = "Default",
        }, ct);
        Assert.True(invite.IsSuccessStatusCode, await invite.Content.ReadAsStringAsync(ct));

        var code = Assert.Contains(email, _emails.InviteCodes);
        var client = _factory.CreateClient();
        var reset = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, code, newPassword = password }, ct);
        Assert.True(reset.IsSuccessStatusCode, await reset.Content.ReadAsStringAsync(ct));

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, ct);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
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

    /// <summary>Keeps the invite codes instead of sending them.</summary>
    private sealed class CapturingAuthEmails : IAuthEmails<User>
    {
        public ConcurrentDictionary<string, string> InviteCodes { get; } = new();

        public Task SendPasswordResetAsync(User user, string code, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendInviteAsync(User user, string code, CancellationToken cancellationToken)
        {
            InviteCodes[user.Email!] = code;
            return Task.CompletedTask;
        }
    }
}
