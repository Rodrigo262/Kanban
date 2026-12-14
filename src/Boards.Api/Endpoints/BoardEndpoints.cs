using Boards.Api.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Boards.Api.Endpoints;

public static class BoardEndpoints
{
    public static IEndpointRouteBuilder MapBoardEndpoints(this IEndpointRouteBuilder app)
    {
        var boards = app.MapGroup("/api/boards").WithTags("Boards")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        boards.MapGet("/", async Task<Ok<IReadOnlyList<BoardSummaryResponse>>> (IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListBoardsAsync(ct)))
            .WithName("ListBoards").WithSummary("List the boards the caller is a member of");

        boards.MapGet("/{boardId:guid}", async Task<Ok<BoardResponse>> (Guid boardId, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetBoardAsync(boardId, ct)))
            .WithName("GetBoard").WithSummary("Get a board with its columns and cards")
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapGet("/{boardId:guid}/membership", async Task<Ok<MembershipResponse>> (Guid boardId, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMembershipAsync(boardId, ct)))
            .WithName("GetMembership").WithSummary("The caller's role in a board")
            .WithDescription("Used by Activity.Api and Realtime.Hub to check access. 404 if the caller is not a member.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapPost("/{boardId:guid}/members", async Task<Created<MemberResponse>> (Guid boardId, AddMemberRequest request, IBoardService service, CancellationToken ct) =>
            {
                var member = await service.AddMemberAsync(boardId, request, ct);
                return TypedResults.Created($"/api/boards/{boardId}/members/{member.UserId}", member);
            })
            .WithName("AddMember").WithSummary("Add someone to the board by the email of their account")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        boards.MapDelete("/{boardId:guid}/members/{userId:guid}", async Task<NoContent> (Guid boardId, Guid userId, IBoardService service, CancellationToken ct) =>
            {
                await service.RemoveMemberAsync(boardId, userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveMember").WithSummary("Remove a member, or leave the board")
            .WithDescription("The owner can remove anyone else; members can only remove themselves. Their cards are unassigned.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapPost("/", async Task<Created<BoardResponse>> (CreateBoardRequest request, IBoardService service, CancellationToken ct) =>
            {
                var board = await service.CreateBoardAsync(request, ct);
                return TypedResults.Created($"/api/boards/{board.Id}", board);
            })
            .WithName("CreateBoard").WithSummary("Create a board");

        boards.MapPut("/{boardId:guid}", async Task<Ok<BoardResponse>> (Guid boardId, UpdateBoardRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RenameBoardAsync(boardId, request, ct)))
            .WithName("RenameBoard").WithSummary("Rename a board (owner only)")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapDelete("/{boardId:guid}", async Task<NoContent> (Guid boardId, IBoardService service, CancellationToken ct) =>
            {
                await service.DeleteBoardAsync(boardId, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteBoard").WithSummary("Delete a board with its columns and cards (owner only)")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
