using Northwind.Application.Common.Interfaces;
using Northwind.Architecture.Tests.Common;
using Northwind.Infrastructure.Persistence;

namespace Northwind.Architecture.Tests;

public class Presentation : TestBase
{
    private static readonly Type IDbContext = typeof(INorthwindDbContext);
    private static readonly Type DbContext = typeof(NorthwindDbContext);

    [Fact]
    public void Endpoints_ShouldNotReferenceDbContext()
    {
        var types = Types
            .InAssembly(PresentationAssembly)
            .That()
            .HaveNameEndingWith("Endpoints");

        var result = types
            .ShouldNot()
            .HaveDependencyOnAny(DbContext.FullName, IDbContext.FullName)
            .GetResult();

        result.Should().BeSuccessful();
    }
}
