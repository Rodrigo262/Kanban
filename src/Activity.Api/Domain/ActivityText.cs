using BuildingBlocks.Contracts;

namespace Activity.Api.Domain;

/// <summary>Turns a board event into the sentence shown in the activity panel.</summary>
public static class ActivityText
{
    public static ActivityEntry? Describe(IntegrationEvent @event)
    {
        if (@event is not BoardEvent boardEvent)
            return null;

        // "Ana moved “Login” from To do to Done": the actor comes from the access token in Boards.Api.
        var who = string.IsNullOrWhiteSpace(@event.ActorName) ? "Someone" : @event.ActorName;
        (string? Summary, Guid? CardId) text = @event switch
        {
            BoardCreated e => ($"{who} created the board “{e.Name}”", null),
            BoardRenamed e => ($"{who} renamed the board from “{e.OldName}” to “{e.Name}”", null),
            MemberAdded e => ($"{who} added {e.DisplayName} to the board", null),
            MemberRemoved e when e.UserId == e.ActorId => ($"{e.DisplayName} left the board", null),
            MemberRemoved e => ($"{who} removed {e.DisplayName} from the board", null),
            ColumnCreated e => ($"{who} added the column “{e.Title}”", null),
            ColumnRenamed e => ($"{who} renamed the column “{e.OldTitle}” to “{e.Title}”", null),
            ColumnMoved e => ($"{who} moved the column “{e.Title}” to position {e.Position + 1}", null),
            ColumnDeleted e => ($"{who} deleted the column “{e.Title}”", null),
            CardCreated e => ($"{who} added “{e.Title}” to {e.ColumnTitle}", e.CardId),
            CardUpdated e => ($"{who} edited “{e.Title}”", e.CardId),
            CardMoved e when e.FromColumnId == e.ToColumnId => ($"{who} reordered “{e.Title}” in {e.ToColumnTitle}", e.CardId),
            CardMoved e => ($"{who} moved “{e.Title}” from {e.FromColumnTitle} to {e.ToColumnTitle}", e.CardId),
            CardAssigned { AssigneeId: null } e => ($"{who} unassigned “{e.Title}”", e.CardId),
            CardAssigned e when e.AssigneeId == e.ActorId => ($"{who} took “{e.Title}”", e.CardId),
            CardAssigned e => ($"{who} assigned “{e.Title}” to {e.AssigneeName ?? "someone"}", e.CardId),
            CardDeleted e => ($"{who} deleted “{e.Title}” from {e.ColumnTitle}", e.CardId),
            _ => (null, null),
        };

        return text.Summary is null
            ? null
            : new ActivityEntry
            {
                Id = @event.EventId,
                BoardId = boardEvent.BoardId,
                CardId = text.CardId,
                Type = EventCatalog.NameOf(@event),
                Summary = text.Summary,
                OccurredAt = @event.OccurredAt,
            };
    }
}
