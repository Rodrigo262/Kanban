using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace BuildingBlocks.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>SignalR sends the token in the query string, since browsers cannot set headers on WebSockets.</summary>
    public const string HubsPath = "/hubs";

    /// <summary>
    /// Validates Kanban access tokens (<c>Jwt</c> section) on every request. Every service does it,
    /// not only the gateway, so a request that skips the gateway is still checked.
    /// </summary>
    public static IServiceCollection AddKanbanAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AccessTokenIssuer>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false; // keep "sub", "name"… as they are in the token
                bearer.SaveToken = true;         // services that call Boards.Api forward the user's token
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = AccessTokenIssuer.SigningKey(jwt),
                    NameClaimType = KanbanClaims.Name,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"].ToString();
                        if (token.Length > 0 && context.HttpContext.Request.Path.StartsWithSegments(HubsPath))
                            context.Token = token;
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>Membership checks against Boards.Api (<c>Services:Boards</c>, e.g. <c>http://boards-api:8080</c>).</summary>
    public static IServiceCollection AddBoardAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddHttpClient<IBoardAccess, BoardAccessClient>(http =>
            http.BaseAddress = new Uri(configuration["Services:Boards"] ?? "http://localhost:5001"));
        return services;
    }

    /// <summary>The bearer token of the current request (needed to call other services as the user).</summary>
    public static string? GetBearerToken(this HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return header["Bearer ".Length..].Trim();
        var query = context.Request.Query["access_token"].ToString();
        return query.Length > 0 ? query : null;
    }
}
