using BuildingBlocks.Contracts;
using BuildingBlocks.Inbox;
using BuildingBlocks.Messaging;
using Microsoft.Extensions.Options;
using Notifications.Worker.Email;
using Notifications.Worker.Infrastructure;

namespace Notifications.Worker.Messaging;

/// <summary>
/// Emails the new assignee of a card. Assigning yourself, or unassigning, sends nothing.
/// The message is marked as processed after the email goes out: if the worker stops in
/// between, the email can be sent again (at least once), never lost.
/// </summary>
public sealed class AssignmentNotifier(
    NotificationsDbContext db,
    IEmailSender sender,
    IOptions<EmailOptions> options,
    ILogger<AssignmentNotifier> logger) : IIntegrationEventHandler
{
    public const string Consumer = "notifications";

    public async Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct)
    {
        if (@event is not CardAssigned { AssigneeId: { } assigneeId, AssigneeEmail: { Length: > 0 } } assigned
            || assigneeId == assigned.ActorId)
            return;

        if (await db.IsProcessedAsync(context.MessageId, Consumer, ct))
        {
            logger.LogInformation("Assignment {MessageId} already notified", context.MessageId);
            return;
        }

        await sender.SendAsync(AssignmentEmail.For(assigned, options.Value.AppBaseUrl), ct);
        logger.LogInformation("Emailed {Email} about card {CardId}", assigned.AssigneeEmail, assigned.CardId);

        db.MarkProcessed(context.MessageId, Consumer);
        await db.SaveChangesAsync(ct);
    }
}
