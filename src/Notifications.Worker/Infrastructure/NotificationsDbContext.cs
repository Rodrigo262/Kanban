using BuildingBlocks.Inbox;
using Microsoft.EntityFrameworkCore;

namespace Notifications.Worker.Infrastructure;

/// <summary>Only remembers which messages were handled, so an assignment never emails twice.</summary>
public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddProcessedMessages();
}
