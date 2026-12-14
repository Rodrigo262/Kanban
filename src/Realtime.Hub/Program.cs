using BuildingBlocks;
using BuildingBlocks.Auth;
using BuildingBlocks.Messaging;
using Realtime.Hub;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddKanbanAuthentication(builder.Configuration);
builder.Services.AddBoardAccess(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddRabbitMq();
// One durable queue for the hub. Running several hub instances would need a queue per
// instance (or a SignalR backplane) so every instance sees every event.
builder.Services.AddEventConsumer<BoardEventForwarder>(builder.Configuration, new ConsumerOptions
{
    Queue = "realtime",
    Bindings = [Binding.AllBoardEvents],
    RetryDelays = [TimeSpan.FromSeconds(1)],
});

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHub<BoardHub>(BoardHub.Path);

await app.RunAsync();

public partial class Program;
