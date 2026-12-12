namespace BuildingBlocks.Messaging;

/// <summary>How a service consumes <c>boards.events</c>.</summary>
public sealed class ConsumerOptions
{
    /// <summary>Durable queue of the service, e.g. <c>activity</c>. Its dead letter queue is <c>{Queue}.dlq</c>.</summary>
    public string Queue { get; set; } = "";

    /// <summary>Routing key patterns bound to the queue, e.g. <c>board.#</c>.</summary>
    public string[] Bindings { get; set; } = [];

    /// <summary>
    /// Wait before each retry of a failed message. One delay queue (<c>{Queue}.retry.N</c>) is
    /// declared per entry; after the last one the message goes to the dead letter queue.
    /// </summary>
    public TimeSpan[] RetryDelays { get; set; } = [];

    public ushort PrefetchCount { get; set; } = 10;
}
