using System.Net;
using System.Net.Http.Json;
using Boards.Api.Application;
using Boards.Api.Infrastructure;
using BuildingBlocks.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Shouldly;

namespace Boards.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OutboxTests(BoardsApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateUser().Client;

    [Fact]
    public async Task MoveCard_PublishesCardMovedWithColumnNames()
    {
        await using var probe = await EventProbe.StartAsync(factory.RabbitMqConnectionString);
        var board = await PostAsync<BoardResponse>("/api/boards", new CreateBoardRequest("Events"));
        var todo = await PostAsync<ColumnResponse>($"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));
        var done = await PostAsync<ColumnResponse>($"/api/boards/{board.Id}/columns", new CreateColumnRequest("Done"));
        var card = await PostAsync<CardResponse>($"/api/boards/{board.Id}/columns/{todo.Id}/cards", new CreateCardRequest("Login", null));

        await PostAsync<CardResponse>($"/api/boards/{board.Id}/cards/{card.Id}/move",
            new MoveCardRequest { ColumnId = done.Id, Position = 0, Version = card.Version });

        var (message, body) = await probe.WaitForAsync("CardMoved", board.Id);
        message.RoutingKey.ShouldBe("board.card.moved");
        message.BasicProperties.Persistent.ShouldBeTrue();
        Guid.Parse(message.BasicProperties.MessageId!).ShouldBe(body.GetProperty("eventId").GetGuid());
        body.GetProperty("cardId").GetGuid().ShouldBe(card.Id);
        body.GetProperty("title").GetString().ShouldBe("Login");
        body.GetProperty("fromColumnTitle").GetString().ShouldBe("To do");
        body.GetProperty("toColumnTitle").GetString().ShouldBe("Done");
        body.GetProperty("version").GetInt32().ShouldBe(2);
        body.GetProperty("actorName").GetString().ShouldBe("Ana");
    }

    [Fact]
    public async Task EveryChange_IsPublishedInOrder()
    {
        await using var probe = await EventProbe.StartAsync(factory.RabbitMqConnectionString);
        var board = await PostAsync<BoardResponse>("/api/boards", new CreateBoardRequest("Order"));
        var column = await PostAsync<ColumnResponse>($"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));
        await PostAsync<CardResponse>($"/api/boards/{board.Id}/columns/{column.Id}/cards", new CreateCardRequest("Login", null));
        (await _client.DeleteAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await probe.WaitForAsync("BoardCreated", board.Id);
        await probe.WaitForAsync("ColumnCreated", board.Id);
        await probe.WaitForAsync("CardCreated", board.Id);
        var (deleted, body) = await probe.WaitForAsync("BoardDeleted", board.Id);
        deleted.RoutingKey.ShouldBe("board.deleted");
        body.GetProperty("name").GetString().ShouldBe("Order");
    }

    [Fact]
    public async Task RejectedMove_WritesNoEvent_AndPublishedMessagesAreMarked()
    {
        var board = await PostAsync<BoardResponse>("/api/boards", new CreateBoardRequest("Conflict"));
        var column = await PostAsync<ColumnResponse>($"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));
        var card = await PostAsync<CardResponse>($"/api/boards/{board.Id}/columns/{column.Id}/cards", new CreateCardRequest("Login", null));

        var stale = await _client.PostAsJsonAsync($"/api/boards/{board.Id}/cards/{card.Id}/move",
            new MoveCardRequest { ColumnId = column.Id, Position = 0, Version = 7 });
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var messages = await WaitUntilPublishedAsync(board.Id, expected: 3);
        messages.Select(m => m.Type).ShouldBe(["BoardCreated", "ColumnCreated", "CardCreated"]);
        messages.ShouldAllBe(m => m.PublishedAt != null && m.Attempts == 0);
    }

    private async Task<List<OutboxMessage>> WaitUntilPublishedAsync(Guid boardId, int expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BoardsDbContext>();
            var messages = await db.Set<OutboxMessage>()
                .Where(m => EF.Functions.JsonContains(m.Payload, $$"""{"boardId":"{{boardId}}"}"""))
                .OrderBy(m => m.OccurredAt)
                .ToListAsync();

            if ((messages.Count == expected && messages.All(m => m.PublishedAt != null)) || DateTime.UtcNow > deadline)
                return messages;
            await Task.Delay(50);
        }
    }

    private async Task<T> PostAsync<T>(string url, object body)
    {
        var response = await _client.PostAsJsonAsync(url, body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
