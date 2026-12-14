namespace Identity.Api.Application;

/// <summary>Creates an account. The password needs at least 8 characters.</summary>
public sealed record RegisterRequest(string Email, string Password, string DisplayName);

/// <summary>Signs in with email and password.</summary>
public sealed record LoginRequest(string Email, string Password);

/// <summary>The signed-in user.</summary>
public sealed record UserResponse(Guid Id, string Email, string DisplayName);

/// <summary>
/// An access token for the <c>Authorization: Bearer</c> header. The refresh token is not in
/// the body: it travels in an httpOnly cookie that page scripts cannot read.
/// </summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, UserResponse User);
