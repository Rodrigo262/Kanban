using System.Net;
using System.Net.Http.Json;
using Boards.Api.Application;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Boards.IntegrationTests;

[Collection(ApiCollection.Name)]
public class BoardsApiTests(BoardsApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateUser().Client;

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OpenApi_DocumentIsServed()
    {
        var response = await _client.GetAsync("/openapi/v1.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("/api/boards/{boardId}/cards/{cardId}/move");
    }

    [Fact]
    public async Task CreateBoard_ReturnsCreatedWithLocation_AndAppearsInList()
    {
        var response = await _client.PostAsJsonAsync("/api/boards", new CreateBoardRequest("Roadmap"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var board = (await response.Content.ReadFromJsonAsync<BoardResponse>())!;
        response.Headers.Location!.ToString().ShouldBe($"/api/boards/{board.Id}");

        var list = await _client.GetFromJsonAsync<List<BoardSummaryResponse>>("/api/boards");
        list!.ShouldContain(b => b.Id == board.Id && b.Name == "Roadmap");
    }

    [Fact]
    public async Task CreateBoard_EmptyName_ReturnsValidationProblem()
    {
        var response = await _client.PostAsJsonAsync("/api/boards", new CreateBoardRequest(" "));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Detail.ShouldBe("Board name is required.");
    }

    [Fact]
    public async Task MoveCard_MissingVersion_ReturnsBadRequest()
    {
        var board = await CreateBoardAsync();
        var column = await CreateColumnAsync(board.Id, "To do");
        var card = await CreateCardAsync(board.Id, column.Id, "A");

        var response = await _client.PostAsJsonAsync($"/api/boards/{board.Id}/cards/{card.Id}/move",
            new { columnId = column.Id, position = 0 });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetBoard_Unknown_ReturnsNotFoundProblem()
    {
        var response = await _client.GetAsync($"/api/boards/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task CreateCard_UnknownColumn_ReturnsNotFound()
    {
        var board = await CreateBoardAsync();

        var response = await _client.PostAsJsonAsync($"/api/boards/{board.Id}/columns/{Guid.NewGuid()}/cards",
            new CreateCardRequest("A", null));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MoveCard_ToAnotherColumn_PersistsPositionsAndVersion()
    {
        var board = await CreateBoardAsync();
        var todo = await CreateColumnAsync(board.Id, "To do");
        var done = await CreateColumnAsync(board.Id, "Done");
        var a = await CreateCardAsync(board.Id, todo.Id, "A");
        await CreateCardAsync(board.Id, todo.Id, "B");
        await CreateCardAsync(board.Id, done.Id, "X");

        var response = await MoveAsync(board.Id, a.Id, done.Id, position: 0, version: a.Version);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var moved = (await response.Content.ReadFromJsonAsync<CardResponse>())!;
        moved.Version.ShouldBe(2);

        var reloaded = await GetBoardAsync(board.Id);
        reloaded.Columns[0].Cards.Select(c => (c.Title, c.Position)).ShouldBe([("B", 0)]);
        reloaded.Columns[1].Cards.Select(c => (c.Title, c.Position)).ShouldBe([("A", 0), ("X", 1)]);
    }

    [Fact]
    public async Task MoveCard_WithStaleVersion_ReturnsConflict()
    {
        var board = await CreateBoardAsync();
        var todo = await CreateColumnAsync(board.Id, "To do");
        var done = await CreateColumnAsync(board.Id, "Done");
        var card = await CreateCardAsync(board.Id, todo.Id, "A");
        (await MoveAsync(board.Id, card.Id, done.Id, 0, card.Version)).EnsureSuccessStatusCode();

        var response = await MoveAsync(board.Id, card.Id, todo.Id, 0, card.Version);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Title.ShouldBe("Version conflict");
        problem.Extensions["currentVersion"]!.ToString().ShouldBe("2");
        (await GetBoardAsync(board.Id)).Columns[1].Cards.ShouldHaveSingleItem().Id.ShouldBe(card.Id);
    }

    [Fact]
    public async Task ConcurrentMoves_OfSameCardVersion_OnlyOneSucceeds()
    {
        var board = await CreateBoardAsync();
        var todo = await CreateColumnAsync(board.Id, "To do");
        var done = await CreateColumnAsync(board.Id, "Done");
        var card = await CreateCardAsync(board.Id, todo.Id, "A");

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => MoveAsync(board.Id, card.Id, done.Id, 0, card.Version)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(4);
    }

    [Fact]
    public async Task UpdateCard_ThenDelete_Works()
    {
        var board = await CreateBoardAsync();
        var column = await CreateColumnAsync(board.Id, "To do");
        var card = await CreateCardAsync(board.Id, column.Id, "A");

        var update = await _client.PutAsJsonAsync($"/api/boards/{board.Id}/cards/{card.Id}",
            new UpdateCardRequest { Title = "A2", Description = "Details", Version = card.Version });
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await update.Content.ReadFromJsonAsync<CardResponse>())!.Description.ShouldBe("Details");

        (await _client.DeleteAsync($"/api/boards/{board.Id}/cards/{card.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/api/boards/{board.Id}/cards/{card.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MoveColumn_AndDeleteColumn_RenumberColumns()
    {
        var board = await CreateBoardAsync();
        await CreateColumnAsync(board.Id, "To do");
        var doing = await CreateColumnAsync(board.Id, "Doing");
        var done = await CreateColumnAsync(board.Id, "Done");
        await CreateCardAsync(board.Id, doing.Id, "A");

        (await _client.PostAsJsonAsync($"/api/boards/{board.Id}/columns/{done.Id}/move",
            new MoveColumnRequest { Position = 0 })).EnsureSuccessStatusCode();
        (await _client.DeleteAsync($"/api/boards/{board.Id}/columns/{doing.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var reloaded = await GetBoardAsync(board.Id);
        reloaded.Columns.Select(c => (c.Title, c.Position)).ShouldBe([("Done", 0), ("To do", 1)]);
    }

    [Fact]
    public async Task RenameAndDeleteBoard_Work()
    {
        var board = await CreateBoardAsync();
        await CreateColumnAsync(board.Id, "To do");

        var rename = await _client.PutAsJsonAsync($"/api/boards/{board.Id}", new UpdateBoardRequest("Renamed"));
        (await rename.Content.ReadFromJsonAsync<BoardResponse>())!.Name.ShouldBe("Renamed");

        (await _client.DeleteAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.DeleteAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<BoardResponse> CreateBoardAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/boards", new CreateBoardRequest("Board"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BoardResponse>())!;
    }

    private async Task<ColumnResponse> CreateColumnAsync(Guid boardId, string title)
    {
        var response = await _client.PostAsJsonAsync($"/api/boards/{boardId}/columns", new CreateColumnRequest(title));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ColumnResponse>())!;
    }

    private async Task<CardResponse> CreateCardAsync(Guid boardId, Guid columnId, string title)
    {
        var response = await _client.PostAsJsonAsync($"/api/boards/{boardId}/columns/{columnId}/cards", new CreateCardRequest(title, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CardResponse>())!;
    }

    private async Task<BoardResponse> GetBoardAsync(Guid boardId) =>
        (await _client.GetFromJsonAsync<BoardResponse>($"/api/boards/{boardId}"))!;

    private Task<HttpResponseMessage> MoveAsync(Guid boardId, Guid cardId, Guid columnId, int position, int version) =>
        _client.PostAsJsonAsync($"/api/boards/{boardId}/cards/{cardId}/move",
            new MoveCardRequest { ColumnId = columnId, Position = position, Version = version });
}
