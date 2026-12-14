using System.Text;
using BuildingBlocks.Contracts;
using Microsoft.EntityFrameworkCore;

namespace BuildingBlocks.Outbox;

public static class OutboxExtensions
{
    /// <summary>Maps the <c>outbox_messages</c> table in the service's DbContext.</summary>
    public static ModelBuilder AddOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable(OutboxMessage.TableName);
            outbox.HasKey(m => m.Id);
            outbox.Property(m => m.Id).ValueGeneratedNever();
            outbox.Property(m => m.Type).HasMaxLength(100);
            outbox.Property(m => m.Exchange).HasMaxLength(100);
            outbox.Property(m => m.RoutingKey).HasMaxLength(200);
            outbox.Property(m => m.Payload).HasColumnType("jsonb");
            outbox.Property(m => m.LastError).HasMaxLength(1000);
            // The dispatcher only reads pending messages, in order.
            outbox.HasIndex(m => m.OccurredAt).HasFilter("\"PublishedAt\" IS NULL");
        });
        return modelBuilder;
    }

    /// <summary>Queues an event; it is written when the DbContext saves, together with the change.</summary>
    public static void AddToOutbox(this DbContext db, IntegrationEvent @event) =>
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = @event.EventId,
            Type = EventCatalog.NameOf(@event),
            Exchange = EventCatalog.ExchangeOf(@event),
            RoutingKey = EventCatalog.RoutingKeyOf(@event),
            Payload = Encoding.UTF8.GetString(EventCatalog.Serialize(@event)),
            OccurredAt = @event.OccurredAt,
        });
}
