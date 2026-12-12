using Activity.Api.Domain;
using BuildingBlocks.Inbox;
using Microsoft.EntityFrameworkCore;

namespace Activity.Api.Infrastructure;

public sealed class ActivityDbContext(DbContextOptions<ActivityDbContext> options) : DbContext(options)
{
    public DbSet<ActivityEntry> Entries => Set<ActivityEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ActivityEntry>(entry =>
        {
            entry.ToTable("activity_entries");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.Type).HasMaxLength(100);
            entry.Property(e => e.Summary).HasMaxLength(1000);
            entry.HasIndex(e => new { e.BoardId, e.OccurredAt }).IsDescending(false, true);
        });

        modelBuilder.AddProcessedMessages();
    }
}
