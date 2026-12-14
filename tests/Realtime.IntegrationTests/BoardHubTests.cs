using System.Text.Json;
using BuildingBlocks.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using RabbitMQ.Client;
using Realtime.Hub;
using Shouldly;

namespace Realtime.IntegrationTests;

public class BoardHubTests(RealtimeHubFactory factory) : IClassFixture<RealtimeHubFactory>
{
    [Fact]
    public async Task EventFromRabbitMq_ReachesOnlyTheBrowsersOfThatBoard()
    {
        var boardId = Guid.NewGuid();
        var (watcher, received) = await ConnectAsync(boardId);
        var (other, otherReceived) = await ConnectAsync(Guid.NewGuid());

        var moved = new CardMoved
        {
            BoardId = boardId, CardId = Guid.NewGuid(), Title = "Login",
            FromColumnId = Guid.NewGuid(), FromColumnTitle = "To do", ToColumnId = Guid.NewGuid(), ToColumnTitle = "Done",
            Position = 0, Version = 2,
        };
        await PublishAsync(moved);

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        message.GetProperty("type").GetString().ShouldBe("CardMoved");
        message.GetProperty("eventId").GetGuid().ShouldBe(moved.EventId);
        message.GetProperty("payload").GetProperty("toColumnTitle").GetString().ShouldBe("Done");

        await Task.Delay(300);
        otherReceived.Task.IsCompleted.ShouldBeFalse();

        await watcher.DisposeAsync();
        await other.DisposeAsync();
    }

    [Fact]
    public async Task LeavingTheBoard_StopsItsEvents()
    {
        var boardId = Guid.NewGuid();
        var (connection, received) = await ConnectAsync(boardId);
        await connection.InvokeAsync(nameof(BoardHub.LeaveBoard), boardId);

        await PublishAsync(new BoardRenamed { BoardId = boardId, OldName = "A", Name = "B" });

        await Task.Delay(1000);
        received.Task.IsCompleted.ShouldBeFalse();
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Connecting_WithoutAToken_IsRejected()
    {
        await using var connection = factory.CreateHubConnection(token: "");

        var ex = await Should.ThrowAsync<HttpRequestException>(() => connection.StartAsync());

        ex.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task JoiningABoardTheUserIsNotIn_Fails()
    {
        var boardId = Guid.NewGuid();
        factory.Access.Deny(boardId);
        await using var connection = factory.CreateHubConnection();
        await connection.StartAsync();

        var ex = await Should.ThrowAsync<HubException>(() => connection.InvokeAsync(nameof(BoardHub.JoinBoard), boardId));

        ex.Message.ShouldContain("Board not found.");
    }

    private async Task<(HubConnection Connection, TaskCompletionSource<JsonElement> Received)> ConnectAsync(Guid boardId)
    {
        var connection = factory.CreateHubConnection();
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(BoardHub.EventMethod, message => received.TrySetResult(message));
        await connection.StartAsync();
        await connection.InvokeAsync(nameof(BoardHub.JoinBoard), boardId);
        return (connection, received);
    }

    private async Task PublishAsync(IntegrationEvent @event)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(factory.RabbitMqConnectionString) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
        var properties = new BasicProperties { MessageId = @event.EventId.ToString(), Type = EventCatalog.NameOf(@event), Persistent = true };
        await channel.BasicPublishAsync(EventCatalog.ExchangeOf(@event), EventCatalog.RoutingKeyOf(@event), mandatory: false, properties, EventCatalog.Serialize(@event));
    }
}
