using ErrorOr;
using MediatR;
using Northwind.Architecture.Tests.Common;

namespace Northwind.Architecture.Tests;

public class Application : TestBase
{
    private static readonly Type IRequestHandler = typeof(IRequestHandler<,>);

    [Fact]
    public void CommandHandlers_ShouldHaveCorrectSuffix()
    {
        var types = Types
            .InAssembly(ApplicationAssembly)
            .That()
            .ResideInNamespaceContaining("Commands")
            .And()
            .ImplementInterface(IRequestHandler);

        var result = types
            .Should()
            .HaveNameEndingWith("CommandHandler")
            .GetResult();

        result.Should().BeSuccessful();
    }

    [Fact]
    public void QueryHandlers_ShouldHaveCorrectSuffix()
    {
        var types = Types
                .InAssembly(ApplicationAssembly)
                .That()
                .ResideInNamespaceContaining("Queries")
                .And()
                .ImplementInterface(IRequestHandler);

        var result = types
            .Should()
            .HaveNameEndingWith("QueryHandler")
            .GetResult();

        result.Should().BeSuccessful();
    }

    // The validation pipeline behaviour is constrained to TResponse : IErrorOr, so a command that returns
    // anything else would silently skip validation.
    [Fact]
    public void Commands_ShouldReturnErrorOr()
    {
        var commandTypes = ApplicationAssembly.GetTypes()
            .Where(t => t.Namespace?.Contains(".Commands", StringComparison.Ordinal) == true)
            .Where(t => t.GetInterfaces().Any(IsMediatRRequest))
            .ToList();

        commandTypes.Should().NotBeEmpty("the rule must be evaluating real commands");

        var failingTypes = commandTypes
            .Where(t => !t.GetInterfaces().Where(IsMediatRRequest).All(ReturnsErrorOr))
            .Select(t => t.FullName)
            .ToList();

        failingTypes.Should().BeEmpty("every command must return ErrorOr<> so that it is validated");
    }

    private static bool IsMediatRRequest(Type i) =>
        i == typeof(IRequest) ||
        (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>));

    private static bool ReturnsErrorOr(Type i) =>
        i.IsGenericType &&
        i.GetGenericArguments()[0] is { IsGenericType: true } response &&
        response.GetGenericTypeDefinition() == typeof(ErrorOr<>);
}
