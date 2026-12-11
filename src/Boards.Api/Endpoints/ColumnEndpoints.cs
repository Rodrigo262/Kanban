using Boards.Api.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Boards.Api.Endpoints;

public static class ColumnEndpoints
{
    public static IEndpointRouteBuilder MapColumnEndpoints(this IEndpointRouteBuilder app)
    {
        var columns = app.MapGroup("/api/boards/{boardId:guid}/columns").WithTags("Columns")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        columns.MapPost("/", async Task<Created<ColumnResponse>> (Guid boardId, CreateColumnRequest request, IBoardService service, CancellationToken ct) =>
            {
                var column = await service.AddColumnAsync(boardId, request, ct);
                return TypedResults.Created($"/api/boards/{boardId}/columns/{column.Id}", column);
            })
            .WithName("CreateColumn").WithSummary("Add a column at the end of the board");

        columns.MapPut("/{columnId:guid}", async Task<Ok<ColumnResponse>> (Guid boardId, Guid columnId, UpdateColumnRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RenameColumnAsync(boardId, columnId, request, ct)))
            .WithName("RenameColumn").WithSummary("Rename a column");

        columns.MapPost("/{columnId:guid}/move", async Task<Ok<BoardResponse>> (Guid boardId, Guid columnId, MoveColumnRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.MoveColumnAsync(boardId, columnId, request, ct)))
            .WithName("MoveColumn").WithSummary("Move a column to another position")
            .WithDescription("Returns the whole board so the client can redraw the column order.");

        columns.MapDelete("/{columnId:guid}", async Task<NoContent> (Guid boardId, Guid columnId, IBoardService service, CancellationToken ct) =>
            {
                await service.DeleteColumnAsync(boardId, columnId, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteColumn").WithSummary("Delete a column with its cards");

        columns.MapPost("/{columnId:guid}/cards", async Task<Created<CardResponse>> (Guid boardId, Guid columnId, CreateCardRequest request, IBoardService service, CancellationToken ct) =>
            {
                var card = await service.AddCardAsync(boardId, columnId, request, ct);
                return TypedResults.Created($"/api/boards/{boardId}/cards/{card.Id}", card);
            })
            .WithTags("Cards")
            .WithName("CreateCard").WithSummary("Add a card at the end of a column");

        return app;
    }
}
