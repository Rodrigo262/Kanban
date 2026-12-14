using System.Net.Http.Json;
using System.Text.Json;
using BuildingBlocks.Contracts;
using RabbitMQ.Client;
using Shouldly;

namespace Notifications.IntegrationTests;

public class AssignmentEmailTests(NotificationsFactory factory) : IClassFixture<NotificationsFactory>
{
    private static readonly Guid Ana = Guid.NewGuid();

    private static CardAssigned Assigned(string assigneeEmail, Guid? assigneeId = null, string title = "Login") => new()
    {
        BoardId = Guid.NewGuid(), CardId = Guid.NewGuid(), Title = title, BoardName = "Launch",
        AssigneeId = assigneeId ?? Guid.NewGuid(), AssigneeName = "Bea", AssigneeEmail = assigneeEmail,
        Version = 2, ActorId = Ana, ActorName = "Ana",
    };

    private static string NewEmail() => $"bea.{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task CardAssigned_EmailsTheAssignee_WithALinkToTheBoard()
    {
        var email = NewEmail();
        var assigned = Assigned(email);

        await PublishAsync(assigned);

        var message = (await WaitForEmailsAsync(email, count: 1)).Single();
        message.GetProperty("Subject").GetString().ShouldBe("Ana assigned you “Login”");
        var full = await factory.Mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{message.GetProperty("ID").GetString()}");
        full.GetProperty("From").GetProperty("Address").GetString().ShouldBe("no-reply@kanban.local");
        var text = full.GetProperty("Text").GetString()!;
        text.ShouldContain("Ana assigned you the card “Login” on the board “Launch”.");
        text.ShouldContain($"http://kanban.test/boards/{assigned.BoardId}");
    }

    [Fact]
    public async Task CardTitle_IsHtmlEncodedInTheEmail()
    {
        var email = NewEmail();

        await PublishAsync(Assigned(email, title: "<script>alert(1)</script>"));

        var message = (await WaitForEmailsAsync(email, count: 1)).Single();
        var full = await factory.Mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/message/{message.GetProperty("ID").GetString()}");
        full.GetProperty("HTML").GetString()!.ShouldContain("&lt;script&gt;");
        full.GetProperty("HTML").GetString()!.ShouldNotContain("<script>");
    }

    [Fact]
    public async Task DuplicateMessage_SendsOneEmail()
    {
        var email = NewEmail();
        var assigned = Assigned(email);
        var sentinel = Assigned(email, title: "Sentinel");

        await PublishAsync(assigned);
        await PublishAsync(assigned);
        await PublishAsync(sentinel); // handled after both copies: once it arrives, they were handled too

        var emails = await WaitForEmailsAsync(email, count: 2);
        await Task.Delay(300);
        emails = await SearchAsync(email);
        emails.Count(e => e.GetProperty("Subject").GetString() == "Ana assigned you “Login”").ShouldBe(1);
        emails.Count.ShouldBe(2);
    }

    [Fact]
    public async Task AssigningYourself_OrUnassigning_SendsNothing()
    {
        var email = NewEmail();

        await PublishAsync(Assigned(email, assigneeId: Ana));                      // Ana takes the card herself
        await PublishAsync(Assigned(email) with { AssigneeId = null, AssigneeName = null }); // unassigned
        await PublishAsync(Assigned(email, title: "Sentinel"));

        await WaitForEmailsAsync(email, count: 1);
        await Task.Delay(300);
        (await SearchAsync(email)).Select(e => e.GetProperty("Subject").GetString()).ShouldBe(["Ana assigned you “Sentinel”"]);
    }

    private async Task PublishAsync(CardAssigned @event)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(factory.RabbitMqConnectionString) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
        var properties = new BasicProperties { MessageId = @event.EventId.ToString(), Type = "CardAssigned", Persistent = true };
        await channel.BasicPublishAsync(EventCatalog.BoardsExchange, "board.card.assigned", mandatory: false, properties, EventCatalog.Serialize(@event));
    }

    private async Task<List<JsonElement>> SearchAsync(string to)
    {
        var result = await factory.Mailpit.GetFromJsonAsync<JsonElement>($"/api/v1/search?query={Uri.EscapeDataString($"to:\"{to}\"")}");
        return [.. result.GetProperty("messages").EnumerateArray()];
    }

    private async Task<List<JsonElement>> WaitForEmailsAsync(string to, int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var emails = await SearchAsync(to);
            if (emails.Count >= count)
                return emails;
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Expected {count} emails to {to}, found {emails.Count}.");
            await Task.Delay(100);
        }
    }
}
