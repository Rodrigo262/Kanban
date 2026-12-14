namespace Identity.Api.Domain;

/// <summary>
/// A refresh token. Only its SHA-256 hash is stored, so a copy of the database cannot be
/// used to sign in. Each use replaces it with a new one (rotation); using a replaced token
/// again means it was stolen, and the whole session family is revoked.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>All the tokens rotated from one sign-in share a family.</summary>
    public Guid FamilyId { get; set; }

    public string TokenHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedById { get; set; }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;
}
