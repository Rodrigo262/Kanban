using Boards.Api.Application;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Boards.Api.Endpoints;

public static class CardEndpoints
{
    public static IEndpointRouteBuilder MapCardEndpoints(this IEndpointRouteBuilder app)
    {
        var cards = app.MapGroup("/api/boards/{boardId:guid}/cards").WithTags("Cards")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        cards.MapGet("/{cardId:guid}", async Task<Ok<CardResponse>> (Guid boardId, Guid cardId, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetCardAsync(boardId, cardId, ct)))
            .WithName("GetCard").WithSummary("Get a card");

        cards.MapPut("/{cardId:guid}", async Task<Ok<CardResponse>> (Guid boardId, Guid cardId, UpdateCardRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateCardAsync(boardId, cardId, request, ct)))
            .WithName("UpdateCard").WithSummary("Edit a card's title and description")
            .WithDescription("Send the card's current version; a stale version returns 409 Conflict.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        cards.MapPost("/{cardId:guid}/move", async Task<Ok<CardResponse>> (Guid boardId, Guid cardId, MoveCardRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.MoveCardAsync(boardId, cardId, request, ct)))
            .WithName("MoveCard").WithSummary("Move a card within its column or to another column")
            .WithDescription("Positions are zero-based and the other cards are renumbered. Send the card's current version; a stale version returns 409 Conflict.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        cards.MapPost("/{cardId:guid}/assign", async Task<Ok<CardResponse>> (Guid boardId, Guid cardId, AssignCardRequest request, IBoardService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AssignCardAsync(boardId, cardId, request, ct)))
            .WithName("AssignCard").WithSummary("Assign a card to a board member, or unassign it")
            .WithDescription("Send assigneeId null to unassign, and the card's current version (409 if stale). The new assignee gets an email.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        cards.MapDelete("/{cardId:guid}", async Task<NoContent> (Guid boardId, Guid cardId, IBoardService service, CancellationToken ct) =>
            {
                await service.DeleteCardAsync(boardId, cardId, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteCard").WithSummary("Delete a card");

        return app;
    }
}
