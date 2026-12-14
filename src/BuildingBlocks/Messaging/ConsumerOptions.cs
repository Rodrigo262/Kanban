namespace BuildingBlocks.Messaging;

/// <summary>Routes the events of <paramref name="Exchange"/> whose routing key matches <paramref name="Pattern"/> to the queue.</summary>
public sealed record Binding(string Exchange, string Pattern)
{
    /// <summary>Every board event: <c>boards.events</c> with <c>board.#</c>.</summary>
    public static Binding AllBoardEvents { get; } = new(Contracts.EventCatalog.BoardsExchange, "board.#");
}

/// <summary>How a service consumes events.</summary>
public sealed class ConsumerOptions
{
    /// <summary>Durable queue of the service, e.g. <c>activity</c>. Its dead letter queue is <c>{Queue}.dlq</c>.</summary>
    public string Queue { get; set; } = "";

    /// <summary>What reaches the queue, e.g. <see cref="Binding.AllBoardEvents"/>.</summary>
    public Binding[] Bindings { get; set; } = [];

    /// <summary>
    /// Wait before each retry of a failed message. One delay queue (<c>{Queue}.retry.N</c>) is
    /// declared per entry; after the last one the message goes to the dead letter queue.
    /// </summary>
    public TimeSpan[] RetryDelays { get; set; } = [];

    public ushort PrefetchCount { get; set; } = 10;
}
