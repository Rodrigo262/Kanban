using Boards.Api.Domain;

namespace Boards.Api.Application;

internal static class Mapping
{
    public static BoardSummaryResponse ToSummary(this Board board) => new(board.Id, board.Name);

    public static BoardResponse ToResponse(this Board board) =>
        new(board.Id, board.Name, [.. board.Columns.Select(ToResponse)]);

    public static ColumnResponse ToResponse(this Column column) =>
        new(column.Id, column.Title, column.Position, [.. column.Cards.Select(ToResponse)]);

    public static CardResponse ToResponse(this Card card) =>
        new(card.Id, card.ColumnId, card.Title, card.Description, card.Position, card.Version);
}
