using Boards.Api.Infrastructure;
using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;

namespace Boards.Api.Messaging;

/// <summary>
/// Keeps the local copy of users up to date from Identity.Api's <c>UserRegistered</c>.
/// An upsert is naturally idempotent: a redelivered message writes the same row again.
/// </summary>
public sealed class UserDirectoryHandler(BoardsDbContext db) : IIntegrationEventHandler
{
    public Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct) =>
        @event is UserRegistered user
            ? db.UpsertUserAsync(user.UserId, user.Email, user.DisplayName, ct)
            : Task.CompletedTask;
}
