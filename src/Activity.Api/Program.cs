using Activity.Api.Endpoints;
using Activity.Api.Infrastructure;
using Activity.Api.Messaging;
using BuildingBlocks;
using BuildingBlocks.Auth;
using BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ActivityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Activity")));
builder.Services.AddHealthChecks().AddDbContextCheck<ActivityDbContext>("postgres");
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

builder.Services.AddKanbanAuthentication(builder.Configuration);
builder.Services.AddBoardAccess(builder.Configuration);

builder.Services.AddRabbitMq();
builder.Services.AddEventConsumer<ActivityEventHandler>(builder.Configuration, new ConsumerOptions
{
    Queue = "activity",
    Bindings = [Binding.AllBoardEvents],
    RetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)],
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapActivityEndpoints();

await app.MigrateActivityDatabaseAsync();
await app.RunAsync();

public partial class Program;
