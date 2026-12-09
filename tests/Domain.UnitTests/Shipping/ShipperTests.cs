using Northwind.Domain.Shipping;

namespace Northwind.Domain.UnitTests.Shipping;

public class ShipperTests
{
    [Fact]
    public void Create_GivenMaximumLengths_Succeeds()
    {
        var shipper = Shipper.Create(new string('c', Shipper.CompanyNameMaxLength),
            new string('1', Shipper.PhoneMaxLength));

        shipper.CompanyName.Should().HaveLength(40);
        shipper.Phone.Should().HaveLength(24);
    }

    [Fact]
    public void Create_GivenCompanyNameTooLong_Throws()
    {
        var act = () => Shipper.Create(new string('c', Shipper.CompanyNameMaxLength + 1), "(503) 555-9831");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenPhoneTooLong_Throws()
    {
        var act = () => Shipper.Create("Speedy Express", new string('1', Shipper.PhoneMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
