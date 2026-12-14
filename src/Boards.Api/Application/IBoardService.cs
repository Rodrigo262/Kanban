namespace Boards.Api.Application;

/// <summary>
/// Use cases of Boards.Api, always on behalf of the current user: boards they are not a
/// member of do not exist for them. Errors are reported with domain exceptions.
/// </summary>
public interface IBoardService
{
    Task<IReadOnlyList<BoardSummaryResponse>> ListBoardsAsync(CancellationToken ct);
    Task<BoardResponse> GetBoardAsync(Guid boardId, CancellationToken ct);
    Task<MembershipResponse> GetMembershipAsync(Guid boardId, CancellationToken ct);
    Task<BoardResponse> CreateBoardAsync(CreateBoardRequest request, CancellationToken ct);
    Task<BoardResponse> RenameBoardAsync(Guid boardId, UpdateBoardRequest request, CancellationToken ct);
    Task DeleteBoardAsync(Guid boardId, CancellationToken ct);

    Task<MemberResponse> AddMemberAsync(Guid boardId, AddMemberRequest request, CancellationToken ct);
    Task RemoveMemberAsync(Guid boardId, Guid userId, CancellationToken ct);

    Task<ColumnResponse> AddColumnAsync(Guid boardId, CreateColumnRequest request, CancellationToken ct);
    Task<ColumnResponse> RenameColumnAsync(Guid boardId, Guid columnId, UpdateColumnRequest request, CancellationToken ct);
    Task<BoardResponse> MoveColumnAsync(Guid boardId, Guid columnId, MoveColumnRequest request, CancellationToken ct);
    Task DeleteColumnAsync(Guid boardId, Guid columnId, CancellationToken ct);

    Task<CardResponse> GetCardAsync(Guid boardId, Guid cardId, CancellationToken ct);
    Task<CardResponse> AddCardAsync(Guid boardId, Guid columnId, CreateCardRequest request, CancellationToken ct);
    Task<CardResponse> UpdateCardAsync(Guid boardId, Guid cardId, UpdateCardRequest request, CancellationToken ct);
    Task<CardResponse> MoveCardAsync(Guid boardId, Guid cardId, MoveCardRequest request, CancellationToken ct);
    Task<CardResponse> AssignCardAsync(Guid boardId, Guid cardId, AssignCardRequest request, CancellationToken ct);
    Task DeleteCardAsync(Guid boardId, Guid cardId, CancellationToken ct);
}
