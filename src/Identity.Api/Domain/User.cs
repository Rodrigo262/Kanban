namespace Identity.Api.Domain;

public sealed class User
{
    public const int EmailMaxLength = 256;
    public const int DisplayNameMaxLength = 60;

    public Guid Id { get; set; }
    public string Email { get; set; } = "";

    /// <summary>Lower-case email, unique: "Ana@x.com" and "ana@x.com" are the same account.</summary>
    public string NormalizedEmail { get; set; } = "";

    public string DisplayName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
