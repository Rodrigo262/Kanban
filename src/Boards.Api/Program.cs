using BuildingBlocks;
using Boards.Api.Application;
using Boards.Api.Endpoints;
using Boards.Api.Infrastructure;
using Boards.Api.Middleware;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBoardsDatabase(builder.Configuration);
builder.Services.AddScoped<IBoardService, BoardService>();
builder.Services.AddRabbitMq();
builder.Services.AddOutboxDispatcher<BoardsDbContext>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// No secrets or auth yet, so the API reference is exposed in every environment.
app.MapOpenApi();
app.MapScalarApiReference();

app.MapHealthChecks("/health");
app.MapGet("/", () => TypedResults.Redirect("/scalar/v1")).ExcludeFromDescription();
app.MapBoardEndpoints();
app.MapColumnEndpoints();
app.MapCardEndpoints();

await app.MigrateBoardsDatabaseAsync();
await app.RunAsync();

public partial class Program;
