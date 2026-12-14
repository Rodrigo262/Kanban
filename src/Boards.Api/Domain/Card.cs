namespace Boards.Api.Domain;

public sealed class Card
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    private Card() { } // EF Core

    internal Card(Guid columnId, string title, string? description, int position)
    {
        Id = Guid.CreateVersion7();
        ColumnId = columnId;
        Title = Guard.RequiredText(title, "Card title", TitleMaxLength);
        Description = Guard.OptionalText(description, "Card description", DescriptionMaxLength);
        Position = position;
        Version = 1;
    }

    public Guid Id { get; private set; }
    public Guid ColumnId { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Description { get; private set; }
    public int Position { get; internal set; }

    /// <summary>The board member responsible for the card, if any.</summary>
    public Guid? AssigneeId { get; private set; }

    /// <summary>
    /// Optimistic concurrency token: increases on every change made to this card by a user
    /// (edit, move or assignment). Re-numbering caused by other cards moving does not change it.
    /// </summary>
    public int Version { get; private set; }

    internal void EnsureVersion(int expectedVersion)
    {
        if (expectedVersion != Version)
            throw new ConcurrencyConflictException("Card", Id, expectedVersion, Version);
    }

    internal void Update(string title, string? description)
    {
        Title = Guard.RequiredText(title, "Card title", TitleMaxLength);
        Description = Guard.OptionalText(description, "Card description", DescriptionMaxLength);
        Version++;
    }

    /// <summary>Returns false when the card already had that assignee (nothing changes).</summary>
    internal bool AssignTo(Guid? assigneeId)
    {
        if (AssigneeId == assigneeId)
            return false;
        AssigneeId = assigneeId;
        Version++;
        return true;
    }

    internal void MoveTo(Guid columnId)
    {
        ColumnId = columnId;
        Version++;
    }
}
