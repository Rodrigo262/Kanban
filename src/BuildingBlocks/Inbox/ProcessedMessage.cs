using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.Inbox;

/// <summary>
/// A message a consumer has already handled. Saved in the same transaction as the
/// handler's changes; its primary key (message id + consumer) makes a duplicate fail.
/// </summary>
public sealed class ProcessedMessage
{
    public Guid MessageId { get; set; }
    public string Consumer { get; set; } = "";
    public DateTimeOffset ProcessedAt { get; set; }
}

public static class InboxExtensions
{
    public static ModelBuilder AddProcessedMessages(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProcessedMessage>(processed =>
        {
            processed.ToTable("processed_messages");
            processed.HasKey(m => new { m.MessageId, m.Consumer });
            processed.Property(m => m.Consumer).HasMaxLength(100);
        });
        return modelBuilder;
    }

    public static Task<bool> IsProcessedAsync(this DbContext db, Guid messageId, string consumer, CancellationToken ct) =>
        db.Set<ProcessedMessage>().AnyAsync(m => m.MessageId == messageId && m.Consumer == consumer, ct);

    public static void MarkProcessed(this DbContext db, Guid messageId, string consumer) =>
        db.Set<ProcessedMessage>().Add(new ProcessedMessage { MessageId = messageId, Consumer = consumer, ProcessedAt = DateTimeOffset.UtcNow });
}
