using System.Text.Json;

namespace BuildingBlocks.Contracts;

/// <summary>
/// The events that travel through RabbitMQ: their wire name (AMQP <c>type</c> property),
/// routing key and JSON format. Consumers bind with patterns such as <c>board.#</c>.
/// </summary>
public static class EventCatalog
{
    public const string Exchange = "boards.events";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<Type, string> RoutingKeys = new()
    {
        [typeof(BoardCreated)] = "board.created",
        [typeof(BoardRenamed)] = "board.renamed",
        [typeof(BoardDeleted)] = "board.deleted",
        [typeof(ColumnCreated)] = "board.column.created",
        [typeof(ColumnRenamed)] = "board.column.renamed",
        [typeof(ColumnMoved)] = "board.column.moved",
        [typeof(ColumnDeleted)] = "board.column.deleted",
        [typeof(CardCreated)] = "board.card.created",
        [typeof(CardUpdated)] = "board.card.updated",
        [typeof(CardMoved)] = "board.card.moved",
        [typeof(CardDeleted)] = "board.card.deleted",
    };

    private static readonly Dictionary<string, Type> TypesByName = RoutingKeys.Keys.ToDictionary(t => t.Name);

    /// <summary>Wire name of an event, e.g. <c>CardMoved</c>.</summary>
    public static string NameOf(IntegrationEvent @event) => @event.GetType().Name;

    public static string RoutingKeyOf(IntegrationEvent @event) =>
        RoutingKeys.TryGetValue(@event.GetType(), out var key)
            ? key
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
