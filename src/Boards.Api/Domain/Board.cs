namespace Boards.Api.Domain;

/// <summary>
/// Aggregate root: a board owns its members and columns, and columns own their cards.
/// Every change goes through this class so positions stay contiguous (0..n-1) and only
/// members are assigned to cards.
/// </summary>
public sealed class Board
{
    public const int NameMaxLength = 100;

    private readonly List<Column> _columns = [];
    private readonly List<BoardMember> _members = [];

    private Board() { } // EF Core

    public Board(string name, Guid ownerId, DateTimeOffset createdAt)
    {
        Id = Guid.CreateVersion7();
        Name = Guard.RequiredText(name, "Board name", NameMaxLength);
        _members.Add(new BoardMember(Id, ownerId, BoardRole.Owner, createdAt));
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;

    public IReadOnlyList<Column> Columns => [.. _columns.OrderBy(c => c.Position)];

    public IReadOnlyList<BoardMember> Members => [.. _members.OrderBy(m => m.JoinedAt)];

    public bool IsMember(Guid userId) => _members.Any(m => m.UserId == userId);

    /// <summary>
    /// Non-members get "not found", the same as for a board that does not exist, so ids
    /// cannot be used to discover other people's boards.
    /// </summary>
    public BoardMember EnsureMember(Guid userId) =>
        _members.FirstOrDefault(m => m.UserId == userId) ?? throw new NotFoundException("Board", Id);

    public void EnsureOwner(Guid userId)
    {
        if (EnsureMember(userId).Role != BoardRole.Owner)
            throw new ForbiddenException("Only the board owner can do this.");
    }

    public BoardMember AddMember(Guid userId, DateTimeOffset joinedAt)
    {
        if (IsMember(userId))
            throw new ConflictException("This person is already a member of the board.");
        var member = new BoardMember(Id, userId, BoardRole.Member, joinedAt);
        _members.Add(member);
        return member;
    }

    /// <summary>
    /// The owner removes anyone else; a member can only remove themselves (leave). Their
    /// cards are left unassigned.
    /// </summary>
    public void RemoveMember(Guid userId, Guid removedBy)
    {
        var member = EnsureMember(userId);
        var remover = EnsureMember(removedBy);
        if (member.Role == BoardRole.Owner)
            throw new DomainException("The owner cannot leave the board; delete it instead.");
        if (userId != removedBy && remover.Role != BoardRole.Owner)
            throw new ForbiddenException("Only the board owner can remove other members.");

        _members.Remove(member);
        foreach (var card in _columns.SelectMany(c => c.CardsInternal).Where(c => c.AssigneeId == userId))
            card.AssignTo(null);
    }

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

    /// <summary>Assigns the card to a board member, or unassigns it with null. Returns false if nothing changed.</summary>
    public bool AssignCard(Guid cardId, Guid? assigneeId, int expectedVersion, out Card card)
    {
        card = GetCard(cardId);
        card.EnsureVersion(expectedVersion);
        if (assigneeId is { } id && !IsMember(id))
            throw new DomainException("Cards can only be assigned to members of the board.");
        return card.AssignTo(assigneeId);
    }

    public void RemoveCard(Guid cardId)
    {
        var card = GetCard(cardId);
        var column = GetColumn(card.ColumnId);
        column.CardsInternal.Remove(card);
        Guard.Renumber(column.Cards, (c, p) => c.Position = p);
    }
}
