using Boards.Api.Domain;
using Boards.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Boards.Api.Application;

/// <summary>
/// Loads the Board aggregate, applies the domain operation and saves it.
/// A stale card version is caught twice: by the domain (version sent by the client)
/// and by EF Core (concurrent save between load and commit), both surfacing as 409.
/// </summary>
public sealed class BoardService(BoardsDbContext db) : IBoardService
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
        await db.SaveChangesAsync(ct);
        return board.ToResponse();
    }

    public Task<BoardResponse> RenameBoardAsync(Guid boardId, UpdateBoardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => { b.Rename(request.Name); return b.ToResponse(); }, ct);

    public async Task DeleteBoardAsync(Guid boardId, CancellationToken ct)
    {
        var deleted = await db.Boards.Where(b => b.Id == boardId).ExecuteDeleteAsync(ct);
        if (deleted == 0)
            throw new NotFoundException("Board", boardId);
    }

    public Task<ColumnResponse> AddColumnAsync(Guid boardId, CreateColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => b.AddColumn(request.Title).ToResponse(), ct);

    public Task<ColumnResponse> RenameColumnAsync(Guid boardId, Guid columnId, UpdateColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => { b.RenameColumn(columnId, request.Title); return b.GetColumn(columnId).ToResponse(); }, ct);

    public Task<BoardResponse> MoveColumnAsync(Guid boardId, Guid columnId, MoveColumnRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => { b.MoveColumn(columnId, request.Position); return b.ToResponse(); }, ct);

    public Task DeleteColumnAsync(Guid boardId, Guid columnId, CancellationToken ct) =>
        ChangeAsync(boardId, b => { b.RemoveColumn(columnId); return true; }, ct);

    public async Task<CardResponse> GetCardAsync(Guid boardId, Guid cardId, CancellationToken ct) =>
        (await LoadAsync(boardId, ct, tracking: false)).GetCard(cardId).ToResponse();

    public Task<CardResponse> AddCardAsync(Guid boardId, Guid columnId, CreateCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => b.AddCard(columnId, request.Title, request.Description).ToResponse(), ct);

    public Task<CardResponse> UpdateCardAsync(Guid boardId, Guid cardId, UpdateCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => b.UpdateCard(cardId, request.Title, request.Description, request.Version).ToResponse(), ct);

    public Task<CardResponse> MoveCardAsync(Guid boardId, Guid cardId, MoveCardRequest request, CancellationToken ct) =>
        ChangeAsync(boardId, b => b.MoveCard(cardId, request.ColumnId, request.Position, request.Version).ToResponse(), ct);

    public Task DeleteCardAsync(Guid boardId, Guid cardId, CancellationToken ct) =>
        ChangeAsync(boardId, b => { b.RemoveCard(cardId); return true; }, ct);

    private async Task<T> ChangeAsync<T>(Guid boardId, Func<Board, T> change, CancellationToken ct)
    {
        var board = await LoadAsync(boardId, ct, tracking: true);
        var result = change(board);
        await db.SaveChangesAsync(ct);
        return result;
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
