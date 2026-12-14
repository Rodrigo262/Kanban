using System.Text.Json;

namespace BuildingBlocks.Contracts;

/// <summary>
/// The events that travel through RabbitMQ: the exchange they go to, their wire name (AMQP
/// <c>type</c> property), routing key and JSON format. Consumers bind with patterns such as <c>board.#</c>.
/// </summary>
public static class EventCatalog
{
    /// <summary>Changes in boards, published by Boards.Api.</summary>
    public const string BoardsExchange = "boards.events";

    /// <summary>Account changes, published by Identity.Api.</summary>
    public const string IdentityExchange = "identity.events";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<Type, (string Exchange, string RoutingKey)> Routes = new()
    {
        [typeof(BoardCreated)] = (BoardsExchange, "board.created"),
        [typeof(BoardRenamed)] = (BoardsExchange, "board.renamed"),
        [typeof(BoardDeleted)] = (BoardsExchange, "board.deleted"),
        [typeof(MemberAdded)] = (BoardsExchange, "board.member.added"),
        [typeof(MemberRemoved)] = (BoardsExchange, "board.member.removed"),
        [typeof(ColumnCreated)] = (BoardsExchange, "board.column.created"),
        [typeof(ColumnRenamed)] = (BoardsExchange, "board.column.renamed"),
        [typeof(ColumnMoved)] = (BoardsExchange, "board.column.moved"),
        [typeof(ColumnDeleted)] = (BoardsExchange, "board.column.deleted"),
        [typeof(CardCreated)] = (BoardsExchange, "board.card.created"),
        [typeof(CardUpdated)] = (BoardsExchange, "board.card.updated"),
        [typeof(CardMoved)] = (BoardsExchange, "board.card.moved"),
        [typeof(CardAssigned)] = (BoardsExchange, "board.card.assigned"),
        [typeof(CardDeleted)] = (BoardsExchange, "board.card.deleted"),
        [typeof(UserRegistered)] = (IdentityExchange, "user.registered"),
    };

    /// <summary>Every exchange events are published to.</summary>
    public static IReadOnlyCollection<string> Exchanges { get; } = Routes.Values.Select(r => r.Exchange).Distinct().ToArray();

    private static readonly Dictionary<string, Type> TypesByName = Routes.Keys.ToDictionary(t => t.Name);

    /// <summary>Wire name of an event, e.g. <c>CardMoved</c>.</summary>
    public static string NameOf(IntegrationEvent @event) => @event.GetType().Name;

    public static string RoutingKeyOf(IntegrationEvent @event) => RouteOf(@event).RoutingKey;

    public static string ExchangeOf(IntegrationEvent @event) => RouteOf(@event).Exchange;

    private static (string Exchange, string RoutingKey) RouteOf(IntegrationEvent @event) =>
        Routes.TryGetValue(@event.GetType(), out var route)
            ? route
            : throw new InvalidOperationException($"{@event.GetType().Name} is not registered in the event catalog.");

    public static byte[] Serialize(IntegrationEvent @event) =>
        JsonSerializer.SerializeToUtf8Bytes(@event, @event.GetType(), JsonOptions);

    /// <summary>
    /// Reads an event from its wire name and JSON body. Returns null when the name is
    /// unknown or the body is not a valid event, so the message can go to the dead letter queue.
    /// </summary>
    public static IntegrationEvent? Deserialize(string? name, ReadOnlySpan<byte> body)
    {
        if (name is null || !TypesByName.TryGetValue(name, out var type))
            return null;

        try
        {
            return JsonSerializer.Deserialize(body, type, JsonOptions) as IntegrationEvent;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
