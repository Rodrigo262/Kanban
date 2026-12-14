using System.Net;
using System.Net.Http.Json;
using Boards.Api.Application;
using Boards.Api.Domain;
using BuildingBlocks.Contracts;
using RabbitMQ.Client;
using Shouldly;

namespace Boards.IntegrationTests;

[Collection(ApiCollection.Name)]
public class MembershipTests(BoardsApiFactory factory)
{
    [Fact]
    public async Task WithoutAToken_EveryBoardEndpointReturns401()
    {
        var anonymous = factory.CreateClient();

        (await anonymous.GetAsync("/api/boards")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync("/api/boards", new CreateBoardRequest("x"))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.GetAsync($"/api/boards/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SomeoneElsesBoard_IsNotFound_AndNotListed()
    {
        var ana = factory.CreateUser("Ana");
        var bea = factory.CreateUser("Bea");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Private"));
        var column = await PostAsync<ColumnResponse>(ana, $"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));

        (await bea.Client.GetAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bea.Client.GetAsync($"/api/boards/{board.Id}/membership")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bea.Client.PostAsJsonAsync($"/api/boards/{board.Id}/columns/{column.Id}/cards", new CreateCardRequest("Sneaky", null)))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bea.Client.GetFromJsonAsync<List<BoardSummaryResponse>>("/api/boards"))!.ShouldNotContain(b => b.Id == board.Id);
    }

    [Fact]
    public async Task CreatedBoard_HasItsCreatorAsOwner()
    {
        var ana = factory.CreateUser("Ana");

        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Mine"));

        board.Role.ShouldBe(BoardRole.Owner);
        board.Members.ShouldHaveSingleItem().ShouldBe(new MemberResponse(ana.Id, "Ana", ana.Email, BoardRole.Owner));
        (await ana.Client.GetFromJsonAsync<MembershipResponse>($"/api/boards/{board.Id}/membership"))!.Role.ShouldBe(BoardRole.Owner);
    }

    [Fact]
    public async Task AddMember_ByEmail_GivesThemAccess()
    {
        var ana = factory.CreateUser("Ana");
        var bea = await factory.CreateKnownUserAsync("Bea");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Shared"));

        var response = await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email.ToUpperInvariant()));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await response.Content.ReadFromJsonAsync<MemberResponse>())!.ShouldBe(new MemberResponse(bea.Id, "Bea", bea.Email, BoardRole.Member));
        var seenByBea = await bea.Client.GetFromJsonAsync<BoardResponse>($"/api/boards/{board.Id}");
        seenByBea!.Role.ShouldBe(BoardRole.Member);
        seenByBea.Members.Select(m => m.DisplayName).ShouldBe(["Ana", "Bea"]);
        (await bea.Client.GetFromJsonAsync<List<BoardSummaryResponse>>("/api/boards"))!.ShouldContain(b => b.Id == board.Id && b.Role == BoardRole.Member);
    }

    [Fact]
    public async Task AddMember_WithAnUnknownEmail_Returns404_AndTwice_Returns409()
    {
        var ana = factory.CreateUser("Ana");
        var bea = await factory.CreateKnownUserAsync("Bea");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Shared"));

        (await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/members", new AddMemberRequest("nobody@example.com")))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await PostAsync<MemberResponse>(ana, $"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email));
        (await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email)))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task OnlyTheOwner_CanRenameOrDeleteTheBoard()
    {
        var ana = factory.CreateUser("Ana");
        var bea = await factory.CreateKnownUserAsync("Bea");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Shared"));
        await PostAsync<MemberResponse>(ana, $"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email));

        (await bea.Client.PutAsJsonAsync($"/api/boards/{board.Id}", new UpdateBoardRequest("Mine now"))).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bea.Client.DeleteAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ana.Client.DeleteAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task AMember_CanLeave_ButNotRemoveOthers()
    {
        var ana = factory.CreateUser("Ana");
        var bea = await factory.CreateKnownUserAsync("Bea");
        var cai = await factory.CreateKnownUserAsync("Cai");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Shared"));
        await PostAsync<MemberResponse>(ana, $"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email));
        await PostAsync<MemberResponse>(ana, $"/api/boards/{board.Id}/members", new AddMemberRequest(cai.Email));

        (await bea.Client.DeleteAsync($"/api/boards/{board.Id}/members/{cai.Id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bea.Client.DeleteAsync($"/api/boards/{board.Id}/members/{bea.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await bea.Client.GetAsync($"/api/boards/{board.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AssignCard_ToAMember_PublishesCardAssignedWithTheirEmail()
    {
        await using var probe = await EventProbe.StartAsync(factory.RabbitMqConnectionString);
        var ana = factory.CreateUser("Ana");
        var bea = await factory.CreateKnownUserAsync("Bea");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Launch"));
        await PostAsync<MemberResponse>(ana, $"/api/boards/{board.Id}/members", new AddMemberRequest(bea.Email));
        var column = await PostAsync<ColumnResponse>(ana, $"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));
        var card = await PostAsync<CardResponse>(ana, $"/api/boards/{board.Id}/columns/{column.Id}/cards", new CreateCardRequest("Login", null));

        var assigned = await PostAsync<CardResponse>(ana, $"/api/boards/{board.Id}/cards/{card.Id}/assign",
            new AssignCardRequest { AssigneeId = bea.Id, Version = card.Version });

        assigned.AssigneeId.ShouldBe(bea.Id);
        assigned.Version.ShouldBe(2);
        var (message, body) = await probe.WaitForAsync("CardAssigned", board.Id);
        message.RoutingKey.ShouldBe("board.card.assigned");
        body.GetProperty("assigneeEmail").GetString().ShouldBe(bea.Email);
        body.GetProperty("assigneeName").GetString().ShouldBe("Bea");
        body.GetProperty("boardName").GetString().ShouldBe("Launch");
        body.GetProperty("actorName").GetString().ShouldBe("Ana");
        body.GetProperty("actorId").GetGuid().ShouldBe(ana.Id);
    }

    [Fact]
    public async Task AssignCard_ToANonMember_Returns400_AndWithAStaleVersion_Returns409()
    {
        var ana = factory.CreateUser("Ana");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Launch"));
        var column = await PostAsync<ColumnResponse>(ana, $"/api/boards/{board.Id}/columns", new CreateColumnRequest("To do"));
        var card = await PostAsync<CardResponse>(ana, $"/api/boards/{board.Id}/columns/{column.Id}/cards", new CreateCardRequest("Login", null));

        (await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/cards/{card.Id}/assign", new AssignCardRequest { AssigneeId = Guid.NewGuid(), Version = 1 }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await PostAsync<CardResponse>(ana, $"/api/boards/{board.Id}/cards/{card.Id}/assign", new AssignCardRequest { AssigneeId = ana.Id, Version = 1 });
        (await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/cards/{card.Id}/assign", new AssignCardRequest { AssigneeId = null, Version = 1 }))
            .StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UserRegistered_FromIdentity_LetsThemBeAddedByEmail()
    {
        var ana = factory.CreateUser("Ana");
        var board = await PostAsync<BoardResponse>(ana, "/api/boards", new CreateBoardRequest("Shared"));
        var newcomer = new UserRegistered { UserId = Guid.CreateVersion7(), Email = $"dani.{Guid.NewGuid():N}@example.com", DisplayName = "Dani" };

        await using (var connection = await new ConnectionFactory { Uri = new Uri(factory.RabbitMqConnectionString) }.CreateConnectionAsync())
        await using (var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true)))
        {
            await channel.ExchangeDeclareAsync(EventCatalog.IdentityExchange, ExchangeType.Topic, durable: true);
            var properties = new BasicProperties { MessageId = newcomer.EventId.ToString(), Type = "UserRegistered", Persistent = true };
            await channel.BasicPublishAsync(EventCatalog.IdentityExchange, "user.registered", mandatory: false, properties, EventCatalog.Serialize(newcomer));
        }

        var deadline = DateTime.UtcNow.AddSeconds(10);
        HttpResponseMessage response;
        do
        {
            response = await ana.Client.PostAsJsonAsync($"/api/boards/{board.Id}/members", new AddMemberRequest(newcomer.Email));
            if (response.StatusCode != HttpStatusCode.NotFound)
                break;
            await Task.Delay(100);
        } while (DateTime.UtcNow < deadline);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await response.Content.ReadFromJsonAsync<MemberResponse>())!.DisplayName.ShouldBe("Dani");
    }

    private static async Task<T> PostAsync<T>(TestUser user, string url, object body)
    {
        var response = await user.Client.PostAsJsonAsync(url, body);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
