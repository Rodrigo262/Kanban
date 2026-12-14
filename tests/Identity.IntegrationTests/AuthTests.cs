using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Contracts;
using Identity.Api.Application;
using RabbitMQ.Client;
using Shouldly;

namespace Identity.IntegrationTests;

[Collection(IdentityCollection.Name)]
public class AuthTests(IdentityApiFactory factory)
{
    private const string Password = "correct horse battery";

    private static string NewEmail() => $"ana.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Register_ReturnsAnAccessToken_AndSetsAnHttpOnlyRefreshCookie()
    {
        var client = factory.CreateCookielessClient();
        var email = NewEmail();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Ana"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        auth.User.Email.ShouldBe(email);
        auth.ExpiresAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(10));

        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        cookie.ShouldStartWith("kanban_refresh=");
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api/auth", Case.Insensitive);

        var me = await MeAsync(client, auth.AccessToken);
        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await me.Content.ReadFromJsonAsync<UserResponse>())!.DisplayName.ShouldBe("Ana");
    }

    [Fact]
    public async Task Register_WithATakenEmail_InAnyCase_Returns409()
    {
        var client = factory.CreateCookielessClient();
        var email = NewEmail();
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Ana"));

        var again = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email.ToUpperInvariant(), Password, "Other"));

        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_WithInvalidFields_ReturnsEveryError()
    {
        var client = factory.CreateCookielessClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("not-an-email", "short", " "));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        errors.EnumerateObject().Select(p => p.Name).ShouldBe(["email", "password", "displayName"], ignoreOrder: true);
    }

    [Fact]
    public async Task Login_WithAWrongPasswordOrUnknownEmail_ReturnsTheSame401()
    {
        var client = factory.CreateCookielessClient();
        var email = NewEmail();
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Ana"));

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "wrong password"));
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(NewEmail(), Password));

        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var a = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknownEmail.Content.ReadFromJsonAsync<JsonElement>();
        b.GetProperty("title").GetString().ShouldBe(a.GetProperty("title").GetString());
        b.GetProperty("detail").GetString().ShouldBe(a.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_IgnoresTheEmailCase()
    {
        var client = factory.CreateCookielessClient();
        var email = NewEmail();
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Ana"));

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest($"  {email.ToUpperInvariant()} ", Password));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Refresh_RotatesTheToken()
    {
        var client = factory.CreateCookielessClient();
        var (_, first) = await RegisterAsync(client);

        var refreshed = await RefreshAsync(client, first);

        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = RefreshCookieOf(refreshed);
        second.ShouldNotBe(first);
        var auth = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;
        (await MeAsync(client, auth.AccessToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RefreshAsync(client, second)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReusingAReplacedRefreshToken_RevokesTheWholeSession()
    {
        var client = factory.CreateCookielessClient();
        var (_, stolen) = await RegisterAsync(client);
        var legitimate = RefreshCookieOf(await RefreshAsync(client, stolen));

        var reuse = await RefreshAsync(client, stolen);

        reuse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RefreshAsync(client, legitimate)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesTheRefreshToken_AndClearsTheCookie()
    {
        var client = factory.CreateCookielessClient();
        var (_, refresh) = await RegisterAsync(client);

        var logout = await SendWithCookieAsync(client, "/api/auth/logout", refresh);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        logout.Headers.GetValues("Set-Cookie").Single().ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
        (await RefreshAsync(client, refresh)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_WithoutACookie_Returns401()
    {
        var response = await factory.CreateCookielessClient().PostAsync("/api/auth/refresh", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_WithoutAToken_Returns401()
    {
        var response = await factory.CreateCookielessClient().GetAsync("/api/auth/me");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_WithATokenSignedWithAnotherKey_Returns401()
    {
        // Same claims, different secret: what a forged token looks like.
        const string forged = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIwMTk0MDAwMC0wMDAwLTcwMDAtODAwMC0wMDAwMDAwMDAwMDAiLCJpc3MiOiJrYW5iYW4taWRlbnRpdHkiLCJhdWQiOiJrYW5iYW4iLCJleHAiOjQxMDI0NDQ4MDB9.c2lnbmVkLXdpdGgtYW5vdGhlci1rZXk";

        (await MeAsync(factory.CreateCookielessClient(), forged)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Register_PublishesUserRegistered()
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(factory.RabbitMqConnectionString) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(EventCatalog.IdentityExchange, ExchangeType.Topic, durable: true);
        var queue = (await channel.QueueDeclareAsync("", durable: false, exclusive: true, autoDelete: true)).QueueName;
        await channel.QueueBindAsync(queue, EventCatalog.IdentityExchange, "user.registered");

        var (auth, _) = await RegisterAsync(factory.CreateCookielessClient());

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var message = await channel.BasicGetAsync(queue, autoAck: true);
            if (message is not null && message.BasicProperties.Type == "UserRegistered")
            {
                var body = JsonDocument.Parse(message.Body).RootElement;
                if (body.GetProperty("userId").GetGuid() != auth.User.Id)
                    continue;
                body.GetProperty("email").GetString().ShouldBe(auth.User.Email);
                body.GetProperty("displayName").GetString().ShouldBe("Ana");
                body.TryGetProperty("password", out _).ShouldBeFalse();
                return;
            }
            await Task.Delay(50);
        }
        throw new TimeoutException("UserRegistered was not published.");
    }

    private static async Task<(AuthResponse Auth, string RefreshToken)> RegisterAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(NewEmail(), Password, "Ana"));
        response.EnsureSuccessStatusCode();
        return ((await response.Content.ReadFromJsonAsync<AuthResponse>())!, RefreshCookieOf(response));
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        SendWithCookieAsync(client, "/api/auth/refresh", refreshToken);

    private static Task<HttpResponseMessage> SendWithCookieAsync(HttpClient client, string url, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("Cookie", $"kanban_refresh={refreshToken}");
        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> MeAsync(HttpClient client, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client.SendAsync(request);
    }

    private static string RefreshCookieOf(HttpResponseMessage response)
    {
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("kanban_refresh="));
        return Uri.UnescapeDataString(cookie["kanban_refresh=".Length..cookie.IndexOf(';')]);
    }
}
