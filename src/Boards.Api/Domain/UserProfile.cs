namespace Boards.Api.Domain;

/// <summary>
/// A user as Boards.Api knows them: a local copy filled from Identity.Api's
/// <c>UserRegistered</c> events, so members can be found by email and shown by name
/// without calling Identity.Api.
/// </summary>
public sealed class UserProfile
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string DisplayName { get; set; } = "";

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
