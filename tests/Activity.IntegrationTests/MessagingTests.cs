using System.Net.Http.Json;
using Activity.Api.Endpoints;
using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;
using Shouldly;

namespace Activity.IntegrationTests;

[Collection(ActivityCollection.Name)]
public class MessagingTests(ActivityApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();
    private TestBroker _broker = null!;

    public async Task InitializeAsync() => _broker = await TestBroker.ConnectAsync(factory.RabbitMqConnectionString);

    public async Task DisposeAsync() => await _broker.DisposeAsync();

    private static CardMoved Moved(Guid boardId, string title = "Login") => new()
    {
        BoardId = boardId, CardId = Guid.NewGuid(), Title = title,
        FromColumnId = Guid.NewGuid(), FromColumnTitle = "To do", ToColumnId = Guid.NewGuid(), ToColumnTitle = "Done",
        Position = 0, Version = 2,
    };

    private static CardCreated Created(Guid boardId, string title) => new()
    {
        BoardId = boardId, CardId = Guid.NewGuid(), ColumnId = Guid.NewGuid(), ColumnTitle = "To do",
        Title = title, Position = 0, Version = 1,
    };

    [Fact]
    public async Task CardMoved_ReachesTheBoardHistory()
    {
        var boardId = Guid.NewGuid();
        var moved = Moved(boardId);

        await _broker.PublishAsync(moved);

        var entries = await WaitForHistoryAsync(boardId, count: 1);
        entries[0].Id.ShouldBe(moved.EventId);
        entries[0].Type.ShouldBe("CardMoved");
        entries[0].Summary.ShouldBe("Someone moved “Login” from To do to Done");
        entries[0].CardId.ShouldBe(moved.CardId);
    }

    [Fact]
    public async Task DuplicateMessage_IsRecordedOnce()
    {
        var boardId = Guid.NewGuid();
        var moved = Moved(boardId);

        await _broker.PublishAsync(moved);
        await _broker.PublishAsync(moved);
        // Messages are handled in order, so once this one is recorded both copies were handled.
        await _broker.PublishAsync(Created(boardId, "Sentinel"));

        var entries = await WaitForHistoryAsync(boardId, count: 2);
        await Task.Delay(300);
        entries = await GetHistoryAsync(boardId);
        entries.Count(e => e.Id == moved.EventId).ShouldBe(1);
        entries.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData("CardMoved", "this is not json")]
    [InlineData("CardMoved", "{\"boardId\":\"not-a-guid\"}")]
    [InlineData("SomethingUnknown", "{}")]
    public async Task UnreadableMessage_GoesToTheDeadLetterQueue(string type, string body)
    {
        var messageId = Guid.NewGuid();

        await _broker.PublishRawAsync(messageId, type, "board.card.moved", TestBroker.Utf8(body));

        var dead = await _broker.WaitInQueueAsync("activity.dlq", messageId);
        dead.BasicProperties.Type.ShouldBe(type);
    }

    [Fact]
    public async Task FailingHandler_IsRetriedWithDelay_ThenSucceeds()
    {
        var boardId = Guid.NewGuid();
        factory.Failures.FailFor(boardId, times: 2);
        var started = DateTime.UtcNow;

        await _broker.PublishAsync(Moved(boardId));

        await WaitForHistoryAsync(boardId, count: 1);
        factory.Failures.Attempts[boardId].ShouldBe(3);
        (DateTime.UtcNow - started).ShouldBeGreaterThanOrEqualTo(ActivityApiFactory.RetryDelays[0] + ActivityApiFactory.RetryDelays[1]);
    }

    [Fact]
    public async Task HandlerThatKeepsFailing_EndsInTheDeadLetterQueue()
    {
        var boardId = Guid.NewGuid();
        factory.Failures.FailFor(boardId, times: -1);
        var moved = Moved(boardId);

        await _broker.PublishAsync(moved);

        var dead = await _broker.WaitInQueueAsync("activity.dlq", moved.EventId);
        dead.BasicProperties.Headers![EventConsumer.RetryCountHeader].ShouldBe(ActivityApiFactory.RetryDelays.Length);
        factory.Failures.Attempts[boardId].ShouldBe(ActivityApiFactory.RetryDelays.Length + 1);
        (await GetHistoryAsync(boardId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task BoardDeleted_ClearsTheHistory()
    {
        var boardId = Guid.NewGuid();
        await _broker.PublishAsync(Created(boardId, "Login"));
        await WaitForHistoryAsync(boardId, count: 1);

        await _broker.PublishAsync(new BoardDeleted { BoardId = boardId, Name = "Old board" });

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((await GetHistoryAsync(boardId)).Count > 0 && DateTime.UtcNow < deadline)
            await Task.Delay(50);
        (await GetHistoryAsync(boardId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task History_IsNewestFirst_AndLimited()
    {
        var boardId = Guid.NewGuid();
        var start = DateTimeOffset.UtcNow;
        for (var i = 0; i < 3; i++)
            await _broker.PublishAsync(Created(boardId, $"Card {i}") with { OccurredAt = start.AddSeconds(i) });

        await WaitForHistoryAsync(boardId, count: 3);
        var latest = await _client.GetFromJsonAsync<List<ActivityEntryResponse>>($"/api/activity/boards/{boardId}?limit=2");

        latest!.Select(e => e.Summary).ShouldBe(["Someone added “Card 2” to To do", "Someone added “Card 1” to To do"]);
    }

    [Fact]
    public async Task History_WithoutAToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync($"/api/activity/boards/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task History_OfABoardTheUserIsNotIn_Returns404()
    {
        var boardId = Guid.NewGuid();
        await _broker.PublishAsync(Created(boardId, "Secret"));
        await WaitForHistoryAsync(boardId, count: 1);
        factory.Access.Deny(boardId);

        var response = await _client.GetAsync($"/api/activity/boards/{boardId}");

        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.NotFound);
    }

    private Task<List<ActivityEntryResponse>> GetHistoryAsync(Guid boardId) =>
        _client.GetFromJsonAsync<List<ActivityEntryResponse>>($"/api/activity/boards/{boardId}")!;

    private async Task<List<ActivityEntryResponse>> WaitForHistoryAsync(Guid boardId, int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var entries = (await GetHistoryAsync(boardId))!;
            if (entries.Count >= count)
                return entries;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Expected {count} entries for board {boardId}, found {entries.Count}.");
            await Task.Delay(50);
        }
    }
}
