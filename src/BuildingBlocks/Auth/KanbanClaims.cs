using System.Security.Claims;

namespace BuildingBlocks.Auth;

/// <summary>Claim names in Kanban access tokens (standard JWT names, not mapped to .NET's long URIs).</summary>
public static class KanbanClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";

    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(UserId), out var id)
            ? id
            : throw new InvalidOperationException("The user has no valid 'sub' claim.");

    public static string GetDisplayName(this ClaimsPrincipal user) => user.FindFirstValue(Name) ?? "";

    public static string GetEmail(this ClaimsPrincipal user) => user.FindFirstValue(Email) ?? "";
}
