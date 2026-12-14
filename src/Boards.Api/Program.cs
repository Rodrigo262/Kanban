using Boards.Api.Application;
using Boards.Api.Endpoints;
using Boards.Api.Infrastructure;
using Boards.Api.Messaging;
using Boards.Api.Middleware;
using BuildingBlocks;
using BuildingBlocks.Auth;
using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBoardsDatabase(builder.Configuration);
builder.Services.AddKanbanAuthentication(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IBoardService, BoardService>();

builder.Services.AddRabbitMq();
builder.Services.AddOutboxDispatcher<BoardsDbContext>();
builder.Services.AddEventConsumer<UserDirectoryHandler>(builder.Configuration, new ConsumerOptions
{
    Queue = "boards",
    Bindings = [new Binding(EventCatalog.IdentityExchange, "user.registered")],
    RetryDelays = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)],
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    // Lets the Scalar reference send "Authorization: Bearer <token>" (paste one from /api/auth/login).
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    };
    document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
    return Task.CompletedTask;
}));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

// The API reference holds no secrets: every endpoint still needs a token.
app.MapOpenApi();
app.MapScalarApiReference();

app.MapHealthChecks("/health");
app.MapGet("/", () => TypedResults.Redirect("/scalar/v1")).ExcludeFromDescription();

var api = app.MapGroup("").RequireAuthorization();
api.MapBoardEndpoints();
api.MapColumnEndpoints();
api.MapCardEndpoints();

await app.MigrateBoardsDatabaseAsync();
await app.RunAsync();

public partial class Program;
