using System.Reflection;
using BuildingBlocks.Contracts;
using NetArchTest.Rules;
using Shouldly;

namespace Architecture.Tests;

/// <summary>Microservices share only BuildingBlocks: events travel through RabbitMQ, never as project references.</summary>
public class ServiceBoundaryTests
{
    private static readonly string[] Services =
        ["Boards.Api", "Identity.Api", "Activity.Api", "Notifications.Worker", "Realtime.Hub", "Gateway"];

    public static TheoryData<string> ServiceNames => [.. Services];

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void AService_DoesNotReferenceAnotherService(string service)
    {
        var references = Assembly.Load(service).GetReferencedAssemblies().Select(a => a.Name);

        references.Intersect(Services).ShouldBeEmpty();
    }

    [Fact]
    public void EventContracts_OnlyDependOnTheBaseLibrary()
    {
        var result = Types.InAssembly(typeof(IntegrationEvent).Assembly)
            .That().ResideInNamespace("BuildingBlocks.Contracts")
            .ShouldNot().HaveDependencyOnAny("RabbitMQ", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "BuildingBlocks.Messaging", "BuildingBlocks.Outbox")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue($"Breaking the rule: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void EveryEvent_IsASealedRecord_RegisteredInTheCatalog()
    {
        var events = typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(IntegrationEvent)) && !t.IsAbstract)
            .ToList();

        events.ShouldNotBeEmpty();
        foreach (var type in events)
        {
            type.IsSealed.ShouldBeTrue($"{type.Name} should be sealed");
            type.GetMethod("<Clone>$").ShouldNotBeNull($"{type.Name} should be a record");
            var instance = (IntegrationEvent)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            Should.NotThrow(() => EventCatalog.RoutingKeyOf(instance), $"{type.Name} has no routing key");
        }
    }
}
