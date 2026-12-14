using BuildingBlocks;
using BuildingBlocks.Auth;
using Identity.Api.Application;
using Identity.Api.Domain;
using Identity.Api.Endpoints;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Identity")));
builder.Services.AddHealthChecks().AddDbContextCheck<IdentityDbContext>("postgres");
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

builder.Services.AddKanbanAuthentication(builder.Configuration);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>(); // PBKDF2-SHA512, 100,000 iterations
builder.Services.AddScoped<AuthService>();

builder.Services.AddRabbitMq();
builder.Services.AddOutboxDispatcher<IdentityDbContext>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapAuthEndpoints();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
}

await app.RunAsync();

public partial class Program;
