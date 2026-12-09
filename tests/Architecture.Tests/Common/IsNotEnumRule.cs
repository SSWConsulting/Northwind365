using Mono.Cecil;

namespace Northwind.Architecture.Tests.Common;

public class IsNotEnumRule : ICustomRule
{
    public bool MeetsRule(TypeDefinition type) => !type.IsEnum;
}