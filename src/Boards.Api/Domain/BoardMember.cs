namespace Boards.Api.Domain;

public enum BoardRole
{
    /// <summary>Created the board: can rename or delete it and remove other members.</summary>
    Owner,

    /// <summary>Can work with columns and cards, invite people and leave the board.</summary>
    Member,
}

/// <summary>A user who can see and change a board. Users themselves live in Identity.Api.</summary>
public sealed class BoardMember
{
    private BoardMember() { } // EF Core

    internal BoardMember(Guid boardId, Guid userId, BoardRole role, DateTimeOffset joinedAt)
    {
        BoardId = boardId;
        UserId = userId;
        Role = role;
        JoinedAt = joinedAt;
    }

    public Guid BoardId { get; private set; }
    public Guid UserId { get; private set; }
    public BoardRole Role { get; private set; }
    public DateTimeOffset JoinedAt { get; private set; }
}
