using System.Net;
using System.Threading.RateLimiting;
using BuildingBlocks.Auth;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

// The single entry point: the web app only talks to this service, which checks the access
// token, limits request rates and forwards each path to its service (YARP reverse proxy).
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddKanbanAuthentication(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    // Nginx (the web container) is in front and appends the client address to X-Forwarded-For.
    // Only the last hop is trusted, so a client cannot pick its own address to dodge the limits.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var limits = builder.Configuration.GetSection("RateLimits");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Too many requests", Detail = "Wait a moment and try again." },
        });
    };

    // Sign-in and sign-up, per client address: slows down password guessing.
    options.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
        ClientAddress(http),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limits.GetValue("Auth:PermitLimit", 10),
            Window = limits.GetValue("Auth:Window", TimeSpan.FromMinutes(1)),
            QueueLimit = 0,
        }));

    // Everything else, per signed-in user: generous, only stops runaway clients.
    options.AddPolicy("api", http => RateLimitPartition.GetTokenBucketLimiter(
        http.User.Identity?.IsAuthenticated == true ? $"user:{http.User.GetUserId()}" : ClientAddress(http),
        _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = limits.GetValue("Api:TokenLimit", 100),
            TokensPerPeriod = limits.GetValue("Api:TokensPerPeriod", 50),
            ReplenishmentPeriod = TimeSpan.FromSeconds(10),
            QueueLimit = 0,
        }));
});

builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseWebSockets();

app.MapHealthChecks("/health");
app.MapReverseProxy();

await app.RunAsync();

static string ClientAddress(HttpContext http) => $"ip:{http.Connection.RemoteIpAddress ?? IPAddress.None}";

public partial class Program;
