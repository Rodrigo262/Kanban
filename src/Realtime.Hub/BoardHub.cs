using BuildingBlocks.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Realtime.Hub;

/// <summary>
/// Browsers join the group of the board they have open and receive its changes as
/// <c>boardEvent</c> messages. Connecting needs an access token, and joining a board needs
/// to be a member of it (Boards.Api decides).
/// </summary>
[Authorize]
public sealed class BoardHub(IBoardAccess access) : Microsoft.AspNetCore.SignalR.Hub
{
    public const string Path = "/hubs/boards";
    public const string EventMethod = "boardEvent";

    public static string GroupOf(Guid boardId) => $"board:{boardId}";

    public async Task JoinBoard(Guid boardId)
    {
        var token = Context.GetHttpContext()?.GetBearerToken();
        if (token is null || !await access.CanAccessAsync(boardId, token, Context.ConnectionAborted))
            throw new HubException("Board not found.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupOf(boardId));
    }

    public Task LeaveBoard(Guid boardId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupOf(boardId));
}
