namespace Boards.Api.Domain;

/// <summary>
/// Aggregate root: a board owns its columns, and columns own their cards.
/// Every change goes through this class so positions stay contiguous (0..n-1).
/// </summary>
public sealed class Board
{
    public const int NameMaxLength = 100;

    private readonly List<Column> _columns = [];

    private Board() { } // EF Core

    public Board(string name)
    {
        Id = Guid.CreateVersion7();
        Name = Guard.RequiredText(name, "Board name", NameMaxLength);
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    public IReadOnlyList<Column> Columns => [.. _columns.OrderBy(c => c.Position)];

    public void Rename(string name) => Name = Guard.RequiredText(name, "Board name", NameMaxLength);

    public Column AddColumn(string title)
    {
        var column = new Column(Id, title, _columns.Count);
        _columns.Add(column);
        return column;
    }

    public Column GetColumn(Guid columnId) =>
        _columns.FirstOrDefault(c => c.Id == columnId) ?? throw new NotFoundException("Column", columnId);

    public void RenameColumn(Guid columnId, string title) => GetColumn(columnId).Rename(title);

    public void MoveColumn(Guid columnId, int position)
    {
        var column = GetColumn(columnId);
        var others = Columns.Where(c => c.Id != columnId).ToList();
        Guard.InsertAt(others, column, position, (c, p) => c.Position = p);
    }

    /// <summary>Removes a column together with its cards.</summary>
    public void RemoveColumn(Guid columnId)
    {
        var column = GetColumn(columnId);
        _columns.Remove(column);
        Guard.Renumber(Columns, (c, p) => c.Position = p);
    }

    public Card AddCard(Guid columnId, string title, string? description = null) =>
        GetColumn(columnId).AddCard(title, description);

    public Card GetCard(Guid cardId) =>
        _columns.SelectMany(c => c.CardsInternal).FirstOrDefault(c => c.Id == cardId)
        ?? throw new NotFoundException("Card", cardId);

    public Card UpdateCard(Guid cardId, string title, string? description, int expectedVersion)
    {
        var card = GetCard(cardId);
        card.EnsureVersion(expectedVersion);
        card.Update(title, description);
        return card;
    }

    /// <summary>
    /// Moves a card to <paramref name="position"/> of <paramref name="targetColumnId"/> (same or another column),
    /// renumbering the cards of the source and target columns.
    /// </summary>
    public Card MoveCard(Guid cardId, Guid targetColumnId, int position, int expectedVersion)
    {
        var card = GetCard(cardId);
        var target = GetColumn(targetColumnId);
        card.EnsureVersion(expectedVersion);

        var targetCards = target.Cards.Where(c => c.Id != cardId).ToList();
        if (position < 0 || position > targetCards.Count)
            throw new DomainException($"Position must be between 0 and {targetCards.Count}.");

        var source = GetColumn(card.ColumnId);
        if (source != target)
        {
            source.CardsInternal.Remove(card);
            Guard.Renumber(source.Cards, (c, p) => c.Position = p);
            target.CardsInternal.Add(card);
        }

        card.MoveTo(target.Id);
        Guard.InsertAt(targetCards, card, position, (c, p) => c.Position = p);
        return card;
    }

    public void RemoveCard(Guid cardId)
    {
        var card = GetCard(cardId);
        var column = GetColumn(card.ColumnId);
        column.CardsInternal.Remove(card);
        Guard.Renumber(column.Cards, (c, p) => c.Position = p);
    }
}
