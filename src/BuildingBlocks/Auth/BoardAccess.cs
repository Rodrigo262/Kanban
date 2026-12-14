using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Caching.Memory;

namespace BuildingBlocks.Auth;

/// <summary>Whether a user may see a board. Boards.Api owns membership; other services ask it.</summary>
public interface IBoardAccess
{
    Task<bool> CanAccessAsync(Guid boardId, string accessToken, CancellationToken ct);
}

/// <summary>
/// Asks Boards.Api (<c>GET /api/boards/{id}/membership</c>) with the user's own token, so the
/// answer is exactly what Boards.Api would allow. Granted access is cached for a short while.
/// </summary>
public sealed class BoardAccessClient(HttpClient http, IMemoryCache cache) : IBoardAccess
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(30);

    public async Task<bool> CanAccessAsync(Guid boardId, string accessToken, CancellationToken ct)
    {
        var key = (boardId, accessToken);
        if (cache.TryGetValue(key, out _))
            return true;

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/boards/{boardId}/membership");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, ct);

        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return false;
        response.EnsureSuccessStatusCode();

        cache.Set(key, true, CacheFor);
        return true;
    }
}
