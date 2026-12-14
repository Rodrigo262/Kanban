using BuildingBlocks.Contracts;
using BuildingBlocks.Outbox;
using Boards.Api.Domain;
using Boards.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Boards.Api.Application;

/// <summary>
/// Loads the Board aggregate, checks the current user may act on it, applies the domain
/// operation and saves it together with the integration event it produced (transactional
/// outbox), stamped with who made the change. A stale card version is caught twice: by the
/// domain (version sent by the client) and by EF Core (concurrent save between load and
/// commit), both surfacing as 409.
/// </summary>
public sealed class BoardService(BoardsDbContext db, OutboxSignal outbox, ICurrentUser user, TimeProvider clock) : IBoardService
{
    public async Task<IReadOnlyList<BoardSummaryResponse>> ListBoardsAsync(CancellationToken ct)
    {
        var userId = user.Id;
        return await db.Boards.AsNoTracking()
            .SelectMany(b => b.Members.Where(m => m.UserId == userId), (b, m) => new { b.Id, b.Name, m.Role })
            .OrderBy(b => b.Name)
            .Select(b => new BoardSummaryResponse(b.Id, b.Name, b.Role))
            .ToListAsync(ct);
    }

    public async Task<BoardResponse> GetBoardAsync(Guid boardId, CancellationToken ct)
    {
        var board = await LoadAsync(boardId, ct, tracking: false);
        return await ToResponseAsync(board, ct);
    }

    public async Task<MembershipResponse> GetMembershipAsync(Guid boardId, CancellationToken ct)
    {
        var userId = user.Id;
        var role = await db.Boards.AsNoTracking()
            .Where(b => b.Id == boardId)
            .SelectMany(b => b.Members.Where(m => m.UserId == userId).Select(m => (BoardRole?)m.Role))
            .FirstOrDefaultAsync(ct);
        return role is { } r ? new MembershipResponse(boardId, r) : throw new NotFoundException("Board", boardId);
    }

    public async Task<BoardResponse> CreateBoardAsync(CreateBoardRequest request, CancellationToken ct)
    {
        await EnsureCurrentUserProfileAsync(ct);
        var board = new Board(request.Name, user.Id, clock.GetUtcNow());
        db.Boards.Add(board);
        AddEvent(new BoardCreated { BoardId = board.Id, Name = board.Name });
        await SaveAsync(ct);
        return await ToResponseAsync(board, ct);
    }

    public async Task<BoardResponse> RenameBoardAsync(Guid boardId, UpdateBoardRequest request, CancellationToken ct)
    {
        var board = await ChangeAsync(boardId, board =>
        {
            board.EnsureOwner(user.Id);
            var oldName = board.Name;
            board.Rename(request.Name);
            return (board, new BoardRenamed { BoardId = board.Id, OldName = oldName, Name = board.Name });
        }, ct);
        return await ToResponseAsync(board, ct);
    }

    public async Task DeleteBoardAsync(Guid boardId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var board = await db.Boards.Include(b => b.Members).FirstOrDefaultAsync(b => b.Id == boardId, ct)
            ?? throw new NotFoundException("Board", boardId);
        board.EnsureOwner(user.Id);

        await db.Boards.Where(b => b.Id == boardId).ExecuteDeleteAsync(ct);
        db.ChangeTracker.Clear();
        AddEvent(new BoardDeleted { BoardId = boardId, Name = board.Name });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        outbox.Notify();
    }

    public async Task<MemberResponse> AddMemberAsync(Guid boardId, AddMemberRequest request, CancellationToken ct)
    {
        var normalized = UserProfile.Normalize(request.Email ?? "");
        var invited = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, ct)
            ?? throw new UserNotFoundException();

        return await ChangeAsync(boardId, board =>
        {
            var member = board.AddMember(invited.Id, clock.GetUtcNow());
            var users = new Dictionary<Guid, UserProfile> { [invited.Id] = invited };
            return (member.ToResponse(users), new MemberAdded { BoardId = board.Id, UserId = invited.Id, DisplayName = invited.DisplayName });
        }, ct);
    }

    public async Task RemoveMemberAsync(Guid boardId, Guid userId, CancellationToken ct)
    {
        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? "Unknown user";
        await ChangeAsync(boardId, board =>
        {
            board.RemoveMember(userId, removedBy: user.Id);
            return (true, new MemberRemoved { BoardId = board.Id, UserId = userId, DisplayName = name });
        }, ct);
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

    public async Task<BoardResponse> MoveColumnAsync(Guid boardId, Guid columnId, MoveColumnRequest request, CancellationToken ct)
    {
        var board = await ChangeAsync(boardId, board =>
        {
            board.MoveColumn(columnId, request.Position);
            var column = board.GetColumn(columnId);
            return (board, new ColumnMoved
            {
                BoardId = board.Id, ColumnId = column.Id, Title = column.Title, Position = column.Position,
            });
        }, ct);
        return await ToResponseAsync(board, ct);
    }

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

    public async Task<CardResponse> AssignCardAsync(Guid boardId, Guid cardId, AssignCardRequest request, CancellationToken ct)
    {
        var assignee = request.AssigneeId is { } assigneeId
            ? await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == assigneeId, ct)
            : null;

        return await ChangeAsync(boardId, board =>
        {
            var changed = board.AssignCard(cardId, request.AssigneeId, request.Version, out var card);
            IntegrationEvent? @event = changed
                ? new CardAssigned
                {
                    BoardId = board.Id, CardId = card.Id, Title = card.Title, BoardName = board.Name,
                    AssigneeId = card.AssigneeId, AssigneeName = assignee?.DisplayName, AssigneeEmail = assignee?.Email,
                    Version = card.Version,
                }
                : null; // already assigned to that person: nothing to announce
            return (card.ToResponse(), @event);
        }, ct);
    }

    public Task DeleteCardAsync(Guid boardId, Guid cardId, CancellationToken ct) =>
        ChangeAsync(boardId, board =>
        {
            var card = board.GetCard(cardId);
            var column = board.GetColumn(card.ColumnId);
            board.RemoveCard(cardId);
            return (true, new CardDeleted { BoardId = board.Id, CardId = card.Id, Title = card.Title, ColumnTitle = column.Title });
        }, ct);

    /// <summary>Loads the board (members only), applies the change and saves it with its event.</summary>
    private async Task<T> ChangeAsync<T>(Guid boardId, Func<Board, (T Result, IntegrationEvent? Event)> change, CancellationToken ct)
    {
        var board = await LoadAsync(boardId, ct, tracking: true);
        var (result, @event) = change(board);
        if (@event is not null)
            AddEvent(@event);
        await SaveAsync(ct);
        return result;
    }

    private void AddEvent(IntegrationEvent @event) =>
        db.AddToOutbox(@event with { ActorId = user.Id, ActorName = user.DisplayName });

    // SaveChanges runs in a single transaction, so the change and its outbox message commit together.
    private async Task SaveAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        outbox.Notify();
    }

    private async Task<Board> LoadAsync(Guid boardId, CancellationToken ct, bool tracking)
    {
        var query = db.Boards.Include(b => b.Members).Include(b => b.Columns).ThenInclude(c => c.Cards).AsSplitQuery();
        if (!tracking)
            query = query.AsNoTracking();

        var board = await query.FirstOrDefaultAsync(b => b.Id == boardId, ct)
            ?? throw new NotFoundException("Board", boardId);
        board.EnsureMember(user.Id);
        return board;
    }

    private async Task<BoardResponse> ToResponseAsync(Board board, CancellationToken ct)
    {
        var ids = board.Members.Select(m => m.UserId).ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
        return board.ToResponse(user.Id, users);
    }

    /// <summary>
    /// The creator's profile may not have arrived from Identity.Api yet (UserRegistered is
    /// asynchronous), so it is written from the token; the event later fills in the same row.
    /// </summary>
    private Task EnsureCurrentUserProfileAsync(CancellationToken ct) =>
        db.UpsertUserAsync(user.Id, user.Email, user.DisplayName, ct);
}
