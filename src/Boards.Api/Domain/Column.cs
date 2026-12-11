namespace Boards.Api.Domain;

public sealed class Column
{
    public const int TitleMaxLength = 100;

    private readonly List<Card> _cards = [];

    private Column() { } // EF Core

    internal Column(Guid boardId, string title, int position)
    {
        Id = Guid.CreateVersion7();
        BoardId = boardId;
        Title = Guard.RequiredText(title, "Column title", TitleMaxLength);
        Position = position;
    }

    public Guid Id { get; private set; }
    public Guid BoardId { get; private set; }
    public string Title { get; private set; } = null!;
    public int Position { get; internal set; }

    public IReadOnlyList<Card> Cards => [.. _cards.OrderBy(c => c.Position)];

    internal List<Card> CardsInternal => _cards;

    internal void Rename(string title) => Title = Guard.RequiredText(title, "Column title", TitleMaxLength);

    internal Card AddCard(string title, string? description)
    {
        var card = new Card(Id, title, description, _cards.Count);
        _cards.Add(card);
        return card;
    }
}
