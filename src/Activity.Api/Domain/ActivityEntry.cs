namespace Activity.Api.Domain;

/// <summary>One line of a board's history, e.g. “Login” moved from To do to Done.</summary>
public sealed class ActivityEntry
{
    public Guid Id { get; set; }
    public Guid BoardId { get; set; }
    public Guid? CardId { get; set; }

    /// <summary>Event name, e.g. <c>CardMoved</c>.</summary>
    public string Type { get; set; } = "";

    public string Summary { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
