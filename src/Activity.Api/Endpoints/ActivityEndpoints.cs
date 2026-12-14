using Activity.Api.Infrastructure;
using BuildingBlocks.Auth;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Activity.Api.Endpoints;

/// <summary>An entry of a board's history, newest first.</summary>
public sealed record ActivityEntryResponse(Guid Id, string Type, string Summary, Guid? CardId, DateTimeOffset OccurredAt);

public static class ActivityEndpoints
{
    private const int MaxLimit = 100;

    public static IEndpointRouteBuilder MapActivityEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/activity/boards/{boardId:guid}", async Task<Results<Ok<List<ActivityEntryResponse>>, NotFound>> (
                Guid boardId, ActivityDbContext db, IBoardAccess access, HttpContext http, CancellationToken ct, int limit = 30) =>
            {
                // Membership lives in Boards.Api: ask it, as the user, before showing anything.
                var token = http.GetBearerToken();
                if (token is null || !await access.CanAccessAsync(boardId, token, ct))
                    return TypedResults.NotFound();

                var entries = await db.Entries.AsNoTracking()
                    .Where(e => e.BoardId == boardId)
                    .OrderByDescending(e => e.OccurredAt)
                    .Take(Math.Clamp(limit, 1, MaxLimit))
                    .Select(e => new ActivityEntryResponse(e.Id, e.Type, e.Summary, e.CardId, e.OccurredAt))
                    .ToListAsync(ct);
                return TypedResults.Ok(entries);
            })
            .RequireAuthorization()
            .WithTags("Activity")
            .WithName("GetBoardActivity")
            .WithSummary("Latest activity of a board")
            .WithDescription("Entries come from the events Boards.Api publishes, newest first. 404 if the caller is not a member of the board.");

        return app;
    }
}
