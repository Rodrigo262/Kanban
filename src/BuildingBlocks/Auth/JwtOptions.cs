namespace BuildingBlocks.Auth;

/// <summary>
/// The access tokens Identity.Api issues and every other service accepts (section <c>Jwt</c>).
/// They are signed with a shared secret (HMAC-SHA256): simple for a local stack; a public
/// key pair (RS256 with a JWKS endpoint) would avoid sharing the secret.
/// </summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "kanban-identity";
    public string Audience { get; set; } = "kanban";

    /// <summary>At least 32 bytes. Each environment must set its own.</summary>
    public string SigningKey { get; set; } = "";

    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(15);
}
