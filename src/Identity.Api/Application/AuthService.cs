using System.Security.Cryptography;
using System.Text;
using BuildingBlocks.Auth;
using BuildingBlocks.Contracts;
using BuildingBlocks.Outbox;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Identity.Api.Application;

/// <summary>What a sign-in produces: the response body and the refresh token for the cookie.</summary>
public sealed record SignIn(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshExpiresAt);

public sealed class EmailTakenException() : Exception("An account with this email already exists.");

public sealed class AuthService(
    IdentityDbContext db,
    AccessTokenIssuer tokens,
    IPasswordHasher<User> hasher,
    OutboxSignal outbox,
    TimeProvider clock,
    ILogger<AuthService> logger)
{
    public static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(14);

    // Verified when the email is unknown, so a wrong email takes as long as a wrong password
    // and response times do not reveal which accounts exist.
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(new User(), "not-a-real-password");

    public async Task<SignIn> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var user = new User
        {
            Id = Guid.CreateVersion7(),
            Email = request.Email.Trim(),
            NormalizedEmail = User.Normalize(request.Email),
            DisplayName = request.DisplayName.Trim(),
            CreatedAt = clock.GetUtcNow(),
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        db.AddToOutbox(new UserRegistered
        {
            UserId = user.Id, Email = user.Email, DisplayName = user.DisplayName,
            ActorId = user.Id, ActorName = user.DisplayName,
        });
        var signIn = StartSession(user, familyId: Guid.CreateVersion7());

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new EmailTakenException();
        }

        outbox.Notify();
        return signIn;
    }

    public async Task<SignIn?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var normalized = User.Normalize(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalized, ct);
        if (user is null)
        {
            hasher.VerifyHashedPassword(new User(), DummyHash, request.Password);
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
            return null;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, request.Password);

        var signIn = StartSession(user, familyId: Guid.CreateVersion7());
        await db.SaveChangesAsync(ct);
        return signIn;
    }

    /// <summary>Swaps a refresh token for a new access token and a new refresh token.</summary>
    public async Task<SignIn?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == Hash(refreshToken), ct);
        if (token is null)
            return null;

        if (token.RevokedAt is not null)
        {
            // A token that was already used or revoked is back: someone else has a copy.
            logger.LogWarning("Reuse of refresh token {TokenId}; revoking session family {FamilyId}", token.Id, token.FamilyId);
            await RevokeFamilyAsync(token.FamilyId, now, ct);
            return null;
        }

        if (!token.IsActive(now))
            return null;

        var user = await db.Users.SingleAsync(u => u.Id == token.UserId, ct);
        var signIn = StartSession(user, token.FamilyId, out var replacement);
        token.RevokedAt = now;
        token.ReplacedById = replacement.Id;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
        return signIn;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == Hash(refreshToken), ct);
        if (token is not null)
            await RevokeFamilyAsync(token.FamilyId, clock.GetUtcNow(), ct);
    }

    public async Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserResponse(u.Id, u.Email, u.DisplayName))
            .SingleOrDefaultAsync(ct);

    private Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.RevokedAt, now), ct);

    private SignIn StartSession(User user, Guid familyId) => StartSession(user, familyId, out _);

    private SignIn StartSession(User user, Guid familyId, out RefreshToken token)
    {
        var now = clock.GetUtcNow();
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        token = new RefreshToken
        {
            Id = Guid.CreateVersion7(),
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = Hash(refresh),
            CreatedAt = now,
            ExpiresAt = now + RefreshTokenLifetime,
        };
        db.RefreshTokens.Add(token);

        var access = tokens.Issue(user.Id, user.Email, user.DisplayName);
        var response = new AuthResponse(access.Token, access.ExpiresAt, new UserResponse(user.Id, user.Email, user.DisplayName));
        return new SignIn(response, refresh, token.ExpiresAt);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
