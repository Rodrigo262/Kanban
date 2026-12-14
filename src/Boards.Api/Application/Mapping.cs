using Boards.Api.Domain;

namespace Boards.Api.Application;

internal static class Mapping
{
    public static BoardResponse ToResponse(this Board board, Guid userId, IReadOnlyDictionary<Guid, UserProfile> users) =>
        new(board.Id, board.Name, board.EnsureMember(userId).Role,
            [.. board.Members.Select(m => m.ToResponse(users))],
            [.. board.Columns.Select(ToResponse)]);

    public static MemberResponse ToResponse(this BoardMember member, IReadOnlyDictionary<Guid, UserProfile> users) =>
        users.TryGetValue(member.UserId, out var user)
            ? new(member.UserId, user.DisplayName, user.Email, member.Role)
            : new(member.UserId, "Unknown user", "", member.Role);

    public static ColumnResponse ToResponse(this Column column) =>
        new(column.Id, column.Title, column.Position, [.. column.Cards.Select(ToResponse)]);

    public static CardResponse ToResponse(this Card card) =>
        new(card.Id, card.ColumnId, card.Title, card.Description, card.Position, card.AssigneeId, card.Version);
}
