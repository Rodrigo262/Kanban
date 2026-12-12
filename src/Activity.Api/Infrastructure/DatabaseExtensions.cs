using Microsoft.EntityFrameworkCore;

namespace Activity.Api.Infrastructure;

public static class DatabaseExtensions
{
    /// <summary>Applies pending migrations when <c>Database:MigrateOnStartup</c> is true (development and docker compose).</summary>
    public static async Task MigrateActivityDatabaseAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ActivityDbContext>().Database.MigrateAsync();
    }
}
