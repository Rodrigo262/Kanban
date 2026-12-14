using BuildingBlocks;
using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Notifications.Worker.Email;
using Notifications.Worker.Infrastructure;
using Notifications.Worker.Messaging;

// A background worker with no public API: it only exposes /health for Docker.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<NotificationsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Notifications")));
builder.Services.AddHealthChecks().AddDbContextCheck<NotificationsDbContext>("postgres");

builder.Services.AddOptions<EmailOptions>().Bind(builder.Configuration.GetSection(EmailOptions.Section));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

builder.Services.AddRabbitMq();
builder.Services.AddEventConsumer<AssignmentNotifier>(builder.Configuration, new ConsumerOptions
{
    Queue = "notifications",
    Bindings = [new Binding(EventCatalog.BoardsExchange, "board.card.assigned")],
    // Longer waits: when SMTP is down it usually stays down for a while.
    RetryDelays = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)],
});

var app = builder.Build();

app.MapHealthChecks("/health");

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync();
}

await app.RunAsync();

public partial class Program;
