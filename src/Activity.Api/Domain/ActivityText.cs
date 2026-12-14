using BuildingBlocks.Contracts;

namespace Activity.Api.Domain;

/// <summary>Turns a board event into the sentence shown in the activity panel.</summary>
public static class ActivityText
{
    public static ActivityEntry? Describe(IntegrationEvent @event)
    {
        if (@event is not BoardEvent boardEvent)
            return null;

        (string? Summary, Guid? CardId) text = @event switch
        {
            BoardCreated e => ($"Board “{e.Name}” created", null),
            BoardRenamed e => ($"Board renamed from “{e.OldName}” to “{e.Name}”", null),
            ColumnCreated e => ($"Column “{e.Title}” added", null),
            ColumnRenamed e => ($"Column “{e.OldTitle}” renamed to “{e.Title}”", null),
            ColumnMoved e => ($"Column “{e.Title}” moved to position {e.Position + 1}", null),
            ColumnDeleted e => ($"Column “{e.Title}” deleted", null),
            CardCreated e => ($"“{e.Title}” added to {e.ColumnTitle}", e.CardId),
            CardUpdated e => ($"“{e.Title}” edited", e.CardId),
            CardMoved e when e.FromColumnId == e.ToColumnId => ($"“{e.Title}” reordered in {e.ToColumnTitle}", e.CardId),
            CardMoved e => ($"“{e.Title}” moved from {e.FromColumnTitle} to {e.ToColumnTitle}", e.CardId),
            CardDeleted e => ($"“{e.Title}” deleted from {e.ColumnTitle}", e.CardId),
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
