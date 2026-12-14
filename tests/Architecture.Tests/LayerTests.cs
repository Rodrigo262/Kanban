using System.Reflection;
using NetArchTest.Rules;
using Shouldly;

namespace Architecture.Tests;

/// <summary>Dependency rules of Boards.Api's layers (folders and namespaces of one project).</summary>
public class LayerTests
{
    private static readonly Assembly Boards = typeof(Boards.Api.Domain.Board).Assembly;

    [Fact]
    public void Domain_DoesNotDependOnInfrastructureOrFrameworks()
    {
        var result = Types.InAssembly(Boards)
            .That().ResideInNamespace("Boards.Api.Domain")
            .ShouldNot().HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "RabbitMQ", "BuildingBlocks",
                "Boards.Api.Application", "Boards.Api.Infrastructure", "Boards.Api.Endpoints", "Boards.Api.Middleware", "Boards.Api.Messaging")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Application_DoesNotDependOnTheHttpLayer()
    {
        var result = Types.InAssembly(Boards)
            .That().ResideInNamespace("Boards.Api.Application")
            .ShouldNot().HaveDependencyOnAny("Microsoft.AspNetCore", "Boards.Api.Endpoints", "Boards.Api.Middleware")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    [Fact]
    public void Endpoints_GoThroughTheApplicationLayer_NotTheDatabase()
    {
        var result = Types.InAssembly(Boards)
            .That().ResideInNamespace("Boards.Api.Endpoints")
            .ShouldNot().HaveDependencyOnAny("Boards.Api.Infrastructure", "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(Failing(result));
    }

    private static string Failing(TestResult result) =>
        $"Breaking the rule: {string.Join(", ", result.FailingTypeNames ?? [])}";
}
