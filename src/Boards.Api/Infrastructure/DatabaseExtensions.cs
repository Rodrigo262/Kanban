using Microsoft.EntityFrameworkCore;

namespace Boards.Api.Infrastructure;

public static class DatabaseExtensions
{
    public static IServiceCollection AddBoardsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<BoardsDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Boards")));

        services.AddHealthChecks().AddDbContextCheck<BoardsDbContext>("postgres");
        return services;
    }

    /// <summary>Applies pending migrations when <c>Database:MigrateOnStartup</c> is true (development and docker compose).</summary>
    public static async Task MigrateBoardsDatabaseAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BoardsDbContext>();
        await db.Database.MigrateAsync();
    }
}
