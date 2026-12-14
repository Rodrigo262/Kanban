using System.Net;
using Shouldly;

namespace Gateway.IntegrationTests;

public class GatewayTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/api/boards")]
    [InlineData("/api/boards/0194c0de-0000-7000-8000-000000000000")]
    [InlineData("/api/activity/boards/0194c0de-0000-7000-8000-000000000000")]
    [InlineData("/hubs/boards/negotiate")]
    public async Task ProtectedRoutes_WithoutAToken_Return401_WithoutReachingTheService(string path)
    {
        var marker = $"{path}?probe={Guid.NewGuid()}";

        var response = await factory.CreateClient().GetAsync(marker);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        factory.Received.ShouldNotContain(r => r.Path == path && r.Authorization == null);
    }

    [Fact]
    public async Task ProtectedRoute_WithAToken_IsForwardedWithTheTokenIntact()
    {
        var client = factory.CreateSignedInClient();

        var response = await client.GetAsync("/api/boards");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("backend saw /api/boards");
        factory.Received.ShouldContain(r => r.Path == "/api/boards" && r.Authorization == client.DefaultRequestHeaders.Authorization!.ToString());
    }

    [Fact]
    public async Task ATokenSignedWithAnotherKey_IsRejected()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",
            "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiJ4IiwiaXNzIjoia2FuYmFuLWlkZW50aXR5IiwiYXVkIjoia2FuYmFuIiwiZXhwIjo0MTAyNDQ0ODAwfQ.Zm9yZ2Vk");

        (await client.GetAsync("/api/boards")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Hubs_AcceptTheTokenInTheQueryString_AsWebSocketsSendIt()
    {
        var response = await factory.CreateClient().PostAsync($"/hubs/boards/negotiate?access_token={factory.CreateToken()}", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.Received.ShouldContain(r => r.Path == "/hubs/boards/negotiate");
    }

    [Fact]
    public async Task UnknownPaths_Return404()
    {
        (await factory.CreateSignedInClient().GetAsync("/api/secrets")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Health_IsServedByTheGatewayItself()
    {
        (await factory.CreateClient().GetAsync("/health")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}

/// <summary>In its own class (and fixture) so the limit is not spent by other tests.</summary>
public class AuthRateLimitTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Fact]
    public async Task AuthRoutes_AreOpen_ButLimitedPerClient()
    {
        var client = factory.CreateClient();

        for (var i = 0; i < GatewayFactory.AuthPermitLimit; i++)
            (await client.PostAsync("/api/auth/login", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var limited = await client.PostAsync("/api/auth/login", null);

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.ShouldNotBeNull();
        limited.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        factory.Received.Count(r => r.Path == "/api/auth/login").ShouldBe(GatewayFactory.AuthPermitLimit);
    }
}

/// <summary>The web app refreshes on every page load, so reloading must not spend the sign-in limit.</summary>
public class SessionRefreshLimitTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Fact]
    public async Task Refresh_IsNotLimitedLikeSignIn()
    {
        var client = factory.CreateClient();

        for (var i = 0; i < GatewayFactory.AuthPermitLimit * 3; i++)
            (await client.PostAsync("/api/auth/refresh", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await client.PostAsync("/api/auth/login", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
