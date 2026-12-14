using Activity.Api.Domain;
using Activity.Api.Infrastructure;
using BuildingBlocks.Contracts;
using BuildingBlocks.Inbox;
using BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Activity.Api.Messaging;

/// <summary>
/// Writes board events to the activity history. Idempotent: the message id is stored in
/// <c>processed_messages</c> in the same transaction, so a redelivered message is skipped.
/// </summary>
public sealed class ActivityEventHandler(ActivityDbContext db, ILogger<ActivityEventHandler> logger) : IIntegrationEventHandler
{
    public const string Consumer = "activity";

    public async Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct)
    {
        if (await db.IsProcessedAsync(context.MessageId, Consumer, ct))
        {
            logger.LogInformation("Skipping duplicate message {MessageId}", context.MessageId);
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        if (@event is BoardDeleted deleted)
        {
            // The board is gone: its history goes with it.
            await db.Entries.Where(e => e.BoardId == deleted.BoardId).ExecuteDeleteAsync(ct);
        }
        else if (ActivityText.Describe(@event) is { } entry)
        {
            db.Entries.Add(entry);
        }

        db.MarkProcessed(context.MessageId, Consumer);

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another delivery of the same message won the race; nothing left to do.
            logger.LogInformation("Message {MessageId} was processed concurrently", context.MessageId);
        }
    }
}
