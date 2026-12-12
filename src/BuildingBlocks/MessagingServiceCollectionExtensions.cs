using BuildingBlocks.Messaging;
using BuildingBlocks.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BuildingBlocks;

public static class MessagingServiceCollectionExtensions
{
    /// <summary>Connection to RabbitMQ (<c>ConnectionStrings:RabbitMQ</c>) and the event publisher.</summary>
    public static IServiceCollection AddRabbitMq(this IServiceCollection services)
    {
        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IEventPublisher, RabbitMqEventPublisher>();
        return services;
    }

    /// <summary>Background publishing of the outbox stored in <typeparamref name="TContext"/>.</summary>
    public static IServiceCollection AddOutboxDispatcher<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddSingleton<OutboxSignal>();
        services.AddHostedService<OutboxDispatcher<TContext>>();
        return services;
    }

    /// <summary>
    /// Consumes <c>boards.events</c> into <paramref name="defaults"/>'s queue with <typeparamref name="THandler"/>.
    /// <c>RetryDelays</c> can be overridden in configuration (e.g. <c>Messaging:RetryDelays:0 = 00:00:05</c>).
    /// </summary>
    public static IServiceCollection AddEventConsumer<THandler>(
        this IServiceCollection services, IConfiguration configuration, ConsumerOptions defaults)
        where THandler : class, IIntegrationEventHandler
    {
        services.AddScoped<IIntegrationEventHandler, THandler>();
        services.AddOptions<ConsumerOptions>().Configure(options =>
        {
            options.Queue = defaults.Queue;
            options.Bindings = defaults.Bindings;
            options.PrefetchCount = defaults.PrefetchCount;
            var configured = configuration.GetSection("Messaging:RetryDelays").Get<TimeSpan[]>();
            options.RetryDelays = configured is { Length: > 0 } ? configured : defaults.RetryDelays;
        });
        services.AddHostedService<EventConsumer>();
        return services;
    }
}
