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
            .WithName("ListBoards").WithSummary("List boards");

        boards.MapGet("/{boardId:guid}", async Task<Ok<BoardResponse>> (Guid boardId, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetBoardAsync(boardId, ct)))
            .WithName("GetBoard").WithSummary("Get a board with its columns and cards")
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapPost("/", async Task<Created<BoardResponse>> (CreateBoardRequest request, IBoardService service, CancellationToken ct) =>
            {
                var board = await service.CreateBoardAsync(request, ct);
                return TypedResults.Created($"/api/boards/{board.Id}", board);
            })
            .WithName("CreateBoard").WithSummary("Create a board");

        boards.MapPut("/{boardId:guid}", async Task<Ok<BoardResponse>> (Guid boardId, UpdateBoardRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RenameBoardAsync(boardId, request, ct)))
            .WithName("RenameBoard").WithSummary("Rename a board")
            .ProducesProblem(StatusCodes.Status404NotFound);

        boards.MapDelete("/{boardId:guid}", async Task<NoContent> (Guid boardId, IBoardService service, CancellationToken ct) =>
            {
                await service.DeleteBoardAsync(boardId, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteBoard").WithSummary("Delete a board with its columns and cards")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
