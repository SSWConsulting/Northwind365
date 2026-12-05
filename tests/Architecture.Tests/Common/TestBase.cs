using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common.Base;
using Northwind.Infrastructure.Persistence;
using Northwind.WebUI;
using System.Reflection;

namespace Northwind.Architecture.Tests.Common;

public abstract class TestBase
{
    protected static readonly Assembly DomainAssembly = typeof(AggregateRoot<>).Assembly;
    protected static readonly Assembly ApplicationAssembly = typeof(INorthwindDbContext).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(NorthwindDbContext).Assembly;
    protected static readonly Assembly PresentationAssembly = typeof(IWebUiMarker).Assembly;
}
