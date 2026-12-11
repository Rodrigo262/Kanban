using Boards.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddBoardsDatabase(builder.Configuration);

var app = builder.Build();

app.MapHealthChecks("/health");
app.MapGet("/", () => Results.Ok(new { service = "Boards.Api" }));

await app.MigrateBoardsDatabaseAsync();
await app.RunAsync();

public partial class Program;
