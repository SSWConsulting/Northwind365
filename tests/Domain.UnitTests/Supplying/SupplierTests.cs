using Northwind.Domain.Common;
using Northwind.Domain.Supplying;

namespace Northwind.Domain.UnitTests.Supplying;

public class SupplierTests
{
    [Fact]
    public void Create_GivenMaximumLengths_Succeeds()
    {
        var supplier = CreateSupplier();

        supplier.CompanyName.Should().HaveLength(40);
        supplier.ContactName.Should().HaveLength(30);
        supplier.ContactTitle.Should().HaveLength(50);
        supplier.Phone.Should().HaveLength(24);
        supplier.Fax.Should().HaveLength(24);
    }

    [Theory]
    [InlineData("companyName")]
    [InlineData("contactName")]
    [InlineData("contactTitle")]
    [InlineData("phone")]
    [InlineData("fax")]
    public void Create_GivenValueTooLong_Throws(string parameterName)
    {
        var act = () => CreateSupplier(parameterName);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parameterName);
    }

    [Fact]
    public void Create_GivenNulls_Succeeds()
    {
        var act = () => Supplier.Create(null!, null!, null!, CreateAddress(), null!, null!, null!);

        act.Should().NotThrow();
    }

    // Every value at its maximum length, except the one named, which is one character too long
    private static Supplier CreateSupplier(string? tooLong = null)
    {
        string Value(string parameterName, int maxLength) =>
            new('a', parameterName == tooLong ? maxLength + 1 : maxLength);

        return Supplier.Create(Value("companyName", Supplier.CompanyNameMaxLength),
            Value("contactName", Supplier.ContactNameMaxLength), Value("contactTitle", Supplier.ContactTitleMaxLength),
            CreateAddress(), Value("phone", Supplier.PhoneMaxLength), Value("fax", Supplier.FaxMaxLength),
            "https://example.com");
    }

    private static Address CreateAddress() =>
        Address.Create("1 Queen Street", "Brisbane", "QLD", new PostCode("4000"), new Country("Australia"));
}
