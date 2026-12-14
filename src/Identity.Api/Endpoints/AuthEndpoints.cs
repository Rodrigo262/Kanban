using BuildingBlocks.Auth;
using Identity.Api.Application;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Identity.Api.Endpoints;

public static class AuthEndpoints
{
    /// <summary>httpOnly cookie, only sent to <c>/api/auth</c>: page scripts and other APIs never see it.</summary>
    public const string RefreshCookie = "kanban_refresh";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/register", async Task<Results<Created<AuthResponse>, ValidationProblem, ProblemHttpResult>> (
                RegisterRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
            {
                var errors = Validation.Check(request);
                if (errors.Count > 0)
                    return TypedResults.ValidationProblem(errors);

                try
                {
                    var signIn = await service.RegisterAsync(request, ct);
                    SetRefreshCookie(http, signIn);
                    return TypedResults.Created("/api/auth/me", signIn.Response);
                }
                catch (EmailTakenException e)
                {
                    return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status409Conflict, title: "Email already registered");
                }
            })
            .WithName("Register")
            .WithSummary("Create an account and sign in")
            .WithDescription("Returns an access token and sets the refresh token cookie. 409 if the email is taken.");

        auth.MapPost("/login", async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> (
                LoginRequest request, AuthService service, HttpContext http, CancellationToken ct) =>
            {
                var signIn = await service.LoginAsync(request, ct);
                if (signIn is null)
                    return InvalidCredentials();

                SetRefreshCookie(http, signIn);
                return TypedResults.Ok(signIn.Response);
            })
            .WithName("Login")
            .WithSummary("Sign in with email and password")
            .WithDescription("401 with the same message whether the email or the password is wrong.");

        auth.MapPost("/refresh", async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> (
                AuthService service, HttpContext http, CancellationToken ct) =>
            {
                var current = http.Request.Cookies[RefreshCookie];
                var signIn = string.IsNullOrEmpty(current) ? null : await service.RefreshAsync(current, ct);
                if (signIn is null)
                {
                    DeleteRefreshCookie(http);
                    return TypedResults.Problem("Sign in again.", statusCode: StatusCodes.Status401Unauthorized, title: "Session expired");
                }

                SetRefreshCookie(http, signIn);
                return TypedResults.Ok(signIn.Response);
            })
            .WithName("Refresh")
            .WithSummary("Get a new access token")
            .WithDescription("Uses the refresh token cookie and replaces it with a new one.");

        auth.MapPost("/logout", async Task<NoContent> (AuthService service, HttpContext http, CancellationToken ct) =>
            {
                var current = http.Request.Cookies[RefreshCookie];
                if (!string.IsNullOrEmpty(current))
                    await service.LogoutAsync(current, ct);
                DeleteRefreshCookie(http);
                return TypedResults.NoContent();
            })
            .WithName("Logout")
            .WithSummary("Sign out")
            .WithDescription("Revokes the session's refresh tokens. Access tokens already issued last until they expire.");

        auth.MapGet("/me", async Task<Results<Ok<UserResponse>, NotFound>> (
                HttpContext http, AuthService service, CancellationToken ct) =>
            {
                var user = await service.GetUserAsync(http.User.GetUserId(), ct);
                return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
            })
            .RequireAuthorization()
            .WithName("Me")
            .WithSummary("The signed-in user");

        return app;
    }

    private static ProblemHttpResult InvalidCredentials() =>
        TypedResults.Problem("The email or the password is not correct.", statusCode: StatusCodes.Status401Unauthorized, title: "Invalid credentials");

    private static void SetRefreshCookie(HttpContext http, SignIn signIn) =>
        http.Response.Cookies.Append(RefreshCookie, signIn.RefreshToken, CookieOptions(http, signIn.RefreshExpiresAt));

    private static void DeleteRefreshCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, CookieOptions(http, expires: null));

    private static CookieOptions CookieOptions(HttpContext http, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        // Secure would stop the cookie on plain http://localhost; behind HTTPS it is always set.
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires,
    };
}
