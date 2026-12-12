using BuildingBlocks.Contracts;
using BuildingBlocks.Outbox;
using Boards.Api.Domain;
using Boards.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Boards.Api.Application;

/// <summary>
/// Loads the Board aggregate, applies the domain operation and saves it together with the
/// integration events it produced (transactional outbox). A stale card version is caught
/// twice: by the domain (version sent by the client) and by EF Core (concurrent save
/// between load and commit), both surfacing as 409.
/// </summary>
public sealed class BoardService(BoardsDbContext db, OutboxSignal outbox) : IBoardService
{
    public async Task<IReadOnlyList<BoardSummaryResponse>> ListBoardsAsync(CancellationToken ct) =>
        await db.Boards.AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BoardSummaryResponse(b.Id, b.Name))
            .ToListAsync(ct);

    public async Task<BoardResponse> GetBoardAsync(Guid boardId, CancellationToken ct) =>
        (await LoadAsync(boardId, ct, tracking: false)).ToResponse();

    public async Task<BoardResponse> CreateBoardAsync(CreateBoardRequest request, CancellationToken ct)
    {
        var board = new Board(request.Name);
        db.Boards.Add(board);
        db.AddToOutbox(new BoardCreated { BoardId = board.Id, Name = board.Name });
        await SaveAsync(ct);
        return board.ToResponse();
    }

    public Task<BoardResponse> RenameBoardAsync(Guid boardId, UpdateBoardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var oldName = board.Name;
            board.Rename(request.Name);
            return (board.ToResponse(), new BoardRenamed { BoardId = board.Id, OldName = oldName, Name = board.Name });
        }, ct);

    public async Task DeleteBoardAsync(Guid boardId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var name = await db.Boards.Where(b => b.Id == boardId).Select(b => b.Name).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Board", boardId);

        await db.Boards.Where(b => b.Id == boardId).ExecuteDeleteAsync(ct);
        db.AddToOutbox(new BoardDeleted { BoardId = boardId, Name = name });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        outbox.Notify();
    }

    public Task<ColumnResponse> AddColumnAsync(Guid boardId, CreateColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var column = board.AddColumn(request.Title);
            return (column.ToResponse(), new ColumnCreated
            {
                BoardId = board.Id, ColumnId = column.Id, Title = column.Title, Position = column.Position,
            });
        }, ct);

    public Task<ColumnResponse> RenameColumnAsync(Guid boardId, Guid columnId, UpdateColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var column = board.GetColumn(columnId);
            var oldTitle = column.Title;
            board.RenameColumn(columnId, request.Title);
            return (column.ToResponse(), new ColumnRenamed
            {
                BoardId = board.Id, ColumnId = column.Id, OldTitle = oldTitle, Title = column.Title,
            });
        }, ct);

    public Task<BoardResponse> MoveColumnAsync(Guid boardId, Guid columnId, MoveColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            board.MoveColumn(columnId, request.Position);
            var column = board.GetColumn(columnId);
            return (board.ToResponse(), new ColumnMoved
            {
                BoardId = board.Id, ColumnId = column.Id, Title = column.Title, Position = column.Position,
            });
        }, ct);

    public Task DeleteColumnAsync(Guid boardId, Guid columnId, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var column = board.GetColumn(columnId);
            board.RemoveColumn(columnId);
            return (true, new ColumnDeleted { BoardId = board.Id, ColumnId = column.Id, Title = column.Title });
        }, ct);

    public async Task<CardResponse> GetCardAsync(Guid boardId, Guid cardId, CancellationToken ct) =>
        (await LoadAsync(boardId, ct, tracking: false)).GetCard(cardId).ToResponse();

    public Task<CardResponse> AddCardAsync(Guid boardId, Guid columnId, CreateCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var card = board.AddCard(columnId, request.Title, request.Description);
            return (card.ToResponse(), new CardCreated
            {
                BoardId = board.Id, CardId = card.Id, ColumnId = columnId, ColumnTitle = board.GetColumn(columnId).Title,
                Title = card.Title, Position = card.Position, Version = card.Version,
            });
        }, ct);

    public Task<CardResponse> UpdateCardAsync(Guid boardId, Guid cardId, UpdateCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var card = board.UpdateCard(cardId, request.Title, request.Description, request.Version);
            return (card.ToResponse(), new CardUpdated { BoardId = board.Id, CardId = card.Id, Title = card.Title, Version = card.Version });
        }, ct);

    public Task<CardResponse> MoveCardAsync(Guid boardId, Guid cardId, MoveCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var from = board.GetColumn(board.GetCard(cardId).ColumnId);
            var card = board.MoveCard(cardId, request.ColumnId, request.Position, request.Version);
            var to = board.GetColumn(card.ColumnId);
            return (card.ToResponse(), new CardMoved
            {
                BoardId = board.Id, CardId = card.Id, Title = card.Title,
                FromColumnId = from.Id, FromColumnTitle = from.Title, ToColumnId = to.Id, ToColumnTitle = to.Title,
                Position = card.Position, Version = card.Version,
            });
        }, ct);

    public Task DeleteCardAsync(Guid boardId, Guid cardId, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var card = board.GetCard(cardId);
            var column = board.GetColumn(card.ColumnId);
            board.RemoveCard(cardId);
            return (true, new CardDeleted { BoardId = board.Id, CardId = card.Id, Title = card.Title, ColumnTitle = column.Title });
        }, ct);

    private async Task<T> ChangeAsync<T>(Guid boardId, Func<Board, (T Result, IntegrationEvent Event)> change, CancellationToken ct)
    {
        var board = await LoadAsync(boardId, ct, tracking: true);
        var (result, @event) = change(board);
        db.AddToOutbox(@event);
        await SaveAsync(ct);
        return result;
    }

    // SaveChanges runs in a single transaction, so the change and its outbox message commit together.
    private async Task SaveAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        outbox.Notify();
    }

    private async Task<Board> LoadAsync(Guid boardId, CancellationToken ct, bool tracking)
    {
        var query = db.Boards.Include(b => b.Columns).ThenInclude(c => c.Cards).AsSplitQuery();
        if (!tracking)
            query = query.AsNoTracking();

        return await query.FirstOrDefaultAsync(b => b.Id == boardId, ct)
            ?? throw new NotFoundException("Board", boardId);
    }
}
