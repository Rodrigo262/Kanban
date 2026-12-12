using Microsoft.AspNetCore.SignalR;

namespace Realtime.Hub;

/// <summary>
/// Browsers join the group of the board they have open and receive its changes as
/// <c>boardEvent</c> messages. No authentication yet (it arrives with Identity).
/// </summary>
public sealed class BoardHub : Microsoft.AspNetCore.SignalR.Hub
{
    public const string Path = "/hubs/boards";
    public const string EventMethod = "boardEvent";

    public static string GroupOf(Guid boardId) => $"board:{boardId}";

    public Task JoinBoard(Guid boardId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupOf(boardId));

    public Task LeaveBoard(Guid boardId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupOf(boardId));
}
