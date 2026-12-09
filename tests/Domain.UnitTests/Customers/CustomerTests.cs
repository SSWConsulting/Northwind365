using ErrorOr;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Domain.UnitTests.Customers;

public class CustomerTests
{
    private const string QueenslandLandline = "0733333333";
    private const string OtherQueenslandLandline = "0744444444";
    private const string VictorianLandline = "0399999999";

    [Fact]
    public void Create_ShouldRaiseCustomerCreatedEvent()
    {
        // Arrange
        var id = CustomerId.From("ALFKI");

        // Act
        var customer = CreateCustomer(id: id);

        // Assert
        var events = customer.PopDomainEvents();
        events.Should().ContainSingle().Which.Should().Be(new CustomerCreatedEvent(id));
    }

    [Fact]
    public void PopDomainEvents_ShouldClearEvents()
    {
        var customer = CreateCustomer();
        customer.PopDomainEvents();

        customer.PopDomainEvents().Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldSetProperties()
    {
        var customer = CreateCustomer(id: CustomerId.From("ALFKI"));

        customer.Id.Value.Should().Be("ALFKI");
        customer.CompanyName.Should().Be("Alfreds Futterkiste");
        customer.ContactName.Should().Be("Maria Anders");
        customer.ContactTitle.Should().Be("Sales Representative");
        customer.Phone.Number.Should().Be(VictorianLandline);
        customer.Fax.Number.Should().Be(VictorianLandline);
        customer.Orders.Should().BeEmpty();
    }

    [Fact]
    public void Create_GivenQueenslandCustomerAndNonQueenslandPhoneAndFax_ReturnsBothErrors()
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", QueenslandAddress(), new Phone(VictorianLandline), new Phone(VictorianLandline));

        result.IsError.Should().BeTrue();
        result.Errors.Should().BeEquivalentTo([CustomerErrors.PhoneNotInQueensland, CustomerErrors.FaxNotInQueensland]);
    }

    [Fact]
    public void Create_GivenQueenslandCustomerAndNonQueenslandFaxOnly_ReturnsFaxError()
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", QueenslandAddress(), new Phone(QueenslandLandline), new Phone(VictorianLandline));

        result.IsError.Should().BeTrue();
        result.Errors.Should().ContainSingle().Which.Should().Be(CustomerErrors.FaxNotInQueensland);
    }

    [Fact]
    public void Create_GivenQueenslandCustomerAndQueenslandLandlines_Succeeds()
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", QueenslandAddress(), new Phone(QueenslandLandline),
            new Phone(OtherQueenslandLandline));

        result.IsError.Should().BeFalse();
        result.Value.Phone.Number.Should().Be(QueenslandLandline);
        result.Value.Fax.Number.Should().Be(OtherQueenslandLandline);
        result.Value.PopDomainEvents().Should().ContainSingle();
    }

    [Fact]
    public void Create_GivenQueenslandPostCodeOutsideAustralia_Succeeds()
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative",
            Address.Create("1 Queen Street", "Auckland", "AUK", new PostCode("4000"), new Country("New Zealand")),
            new Phone(VictorianLandline), new Phone(VictorianLandline));

        result.IsError.Should().BeFalse();
    }

    [Theory]
    [InlineData("", QueenslandLandline)]
    [InlineData(QueenslandLandline, "")]
    [InlineData("", "")]
    public void Create_GivenQueenslandCustomerAndEmptyPhoneOrFax_Succeeds(string phone, string fax)
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", QueenslandAddress(), new Phone(phone), new Phone(fax));

        result.IsError.Should().BeFalse();
        result.Value.Phone.Number.Should().Be(phone);
        result.Value.Fax.Number.Should().Be(fax);
    }

    [Fact]
    public void Create_GivenQueenslandCustomerAndEmptyFaxButNonQueenslandPhone_ReturnsPhoneErrorOnly()
    {
        var result = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", QueenslandAddress(), new Phone(VictorianLandline), new Phone(""));

        result.IsError.Should().BeTrue();
        result.Errors.Should().ContainSingle().Which.Should().Be(CustomerErrors.PhoneNotInQueensland);
    }

    [Fact]
    public void Create_GivenMaximumIdAndCompanyNameLengths_Succeeds()
    {
        var result = Customer.Create(CustomerId.From(new string('A', Customer.IdMaxLength)),
            new string('c', Customer.CompanyNameMaxLength), "Maria Anders", "Sales Representative",
            QueenslandAddress(), new Phone(QueenslandLandline), new Phone(QueenslandLandline));

        result.IsError.Should().BeFalse();
        result.Value.Id.Value.Should().HaveLength(10);
        result.Value.CompanyName.Should().HaveLength(40);
    }

    [Fact]
    public void Create_GivenIdTooLong_Throws()
    {
        var act = () => Customer.Create(CustomerId.From(new string('A', Customer.IdMaxLength + 1)),
            "Alfreds Futterkiste", "Maria Anders", "Sales Representative", QueenslandAddress(),
            new Phone(QueenslandLandline), new Phone(QueenslandLandline));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenCompanyNameTooLong_Throws()
    {
        var act = () => Customer.Create(CustomerId.From("ALFKI"), new string('c', Customer.CompanyNameMaxLength + 1),
            "Maria Anders", "Sales Representative", QueenslandAddress(), new Phone(QueenslandLandline),
            new Phone(QueenslandLandline));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateCompanyName_GivenMaximumLength_Succeeds()
    {
        var customer = CreateCustomer();

        customer.UpdateCompanyName(new string('c', Customer.CompanyNameMaxLength));

        customer.CompanyName.Should().HaveLength(40);
    }

    [Fact]
    public void UpdateCompanyName_GivenTooLong_ThrowsAndKeepsName()
    {
        var customer = CreateCustomer();

        var act = () => customer.UpdateCompanyName(new string('c', Customer.CompanyNameMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
        customer.CompanyName.Should().Be("Alfreds Futterkiste");
    }

    [Fact]
    public void CanDelete_GivenNoOrders_ReturnsTrue()
    {
        CreateCustomer().CanDelete().Should().BeTrue();
    }

    [Fact]
    public void UpdateContact_GivenNameTooLong_Throws()
    {
        var customer = CreateCustomer();

        var act = () => customer.UpdateContact(new string('a', 31), "Title");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateContact_GivenTitleTooLong_Throws()
    {
        var customer = CreateCustomer();

        var act = () => customer.UpdateContact("Name", new string('a', 51));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateContact_GivenMaximumLengths_Succeeds()
    {
        var customer = CreateCustomer();

        customer.UpdateContact(new string('a', 30), new string('b', 50));

        customer.ContactName.Should().HaveLength(30);
        customer.ContactTitle.Should().HaveLength(50);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdateCompanyName_GivenBlank_Throws(string name)
    {
        var customer = CreateCustomer();

        var act = () => customer.UpdateCompanyName(name);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void UpdateCompanyName_GivenNull_Throws()
    {
        var customer = CreateCustomer();

        var act = () => customer.UpdateCompanyName(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UpdateCompanyName_GivenName_SetsIt()
    {
        var customer = CreateCustomer();

        customer.UpdateCompanyName("Northwind Traders");

        customer.CompanyName.Should().Be("Northwind Traders");
    }

    [Fact]
    public void UpdatePhone_GivenQueenslandCustomerAndNonQueenslandPhone_ReturnsError()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdatePhone(new Phone(VictorianLandline));

        result.IsError.Should().BeTrue();
        result.FirstError.Should().Be(CustomerErrors.PhoneNotInQueensland);
        result.FirstError.Code.Should().Be("Phone");
        result.FirstError.Type.Should().Be(ErrorType.Validation);
        customer.Phone.Number.Should().Be(QueenslandLandline, "the phone must be unchanged after a rejected update");
    }

    [Fact]
    public void UpdatePhone_GivenQueenslandCustomerAndQueenslandLandline_Succeeds()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdatePhone(new Phone(OtherQueenslandLandline));

        result.IsError.Should().BeFalse();
        customer.Phone.Number.Should().Be(OtherQueenslandLandline);
    }

    [Fact]
    public void UpdatePhone_GivenNonQueenslandPostCode_Succeeds()
    {
        var customer = CreateCustomer(postCode: "2000");

        var result = customer.UpdatePhone(new Phone("0299999999"));

        result.IsError.Should().BeFalse();
        customer.Phone.Number.Should().Be("0299999999");
    }

    [Fact]
    public void UpdatePhone_GivenQueenslandPostCodeOutsideAustralia_Succeeds()
    {
        var customer = CreateCustomer(postCode: "4000", country: "New Zealand");

        var result = customer.UpdatePhone(new Phone("0299999999"));

        result.IsError.Should().BeFalse();
    }

    [Fact]
    public void UpdateFax_GivenQueenslandCustomerAndNonQueenslandFax_ReturnsError()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdateFax(new Phone(VictorianLandline));

        result.IsError.Should().BeTrue();
        result.FirstError.Should().Be(CustomerErrors.FaxNotInQueensland);
        result.FirstError.Code.Should().Be("Fax");
        result.FirstError.Type.Should().Be(ErrorType.Validation);
        customer.Fax.Number.Should().Be(QueenslandLandline, "the fax must be unchanged after a rejected update");
    }

    [Fact]
    public void UpdateFax_GivenQueenslandCustomerAndQueenslandLandline_Succeeds()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdateFax(new Phone(OtherQueenslandLandline));

        result.IsError.Should().BeFalse();
        customer.Fax.Number.Should().Be(OtherQueenslandLandline);
    }

    [Fact]
    public void UpdateFax_GivenNonQueenslandPostCode_Succeeds()
    {
        var customer = CreateCustomer(postCode: "3000");

        var result = customer.UpdateFax(new Phone("0399999999"));

        result.IsError.Should().BeFalse();
        customer.Fax.Number.Should().Be("0399999999");
    }

    [Fact]
    public void UpdatePhone_GivenQueenslandCustomerAndEmptyPhone_Succeeds()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdatePhone(new Phone(""));

        result.IsError.Should().BeFalse();
        customer.Phone.Number.Should().BeEmpty();
    }

    [Fact]
    public void UpdateFax_GivenQueenslandCustomerAndEmptyFax_Succeeds()
    {
        var customer = CreateCustomer(postCode: "4000", phone: QueenslandLandline, fax: QueenslandLandline);

        var result = customer.UpdateFax(new Phone(""));

        result.IsError.Should().BeFalse();
        customer.Fax.Number.Should().BeEmpty();
    }

    [Fact]
    public void CustomerErrors_ShouldHaveExpectedMessages()
    {
        CustomerErrors.PhoneNotInQueensland.Description.Should().Be("Queensland customers must have a Queensland phone number.");
        CustomerErrors.FaxNotInQueensland.Description.Should().Be("Queensland customers must have a Queensland fax number.");
    }

    private static Address QueenslandAddress() =>
        Address.Create("1 Queen Street", "Brisbane", "QLD", new PostCode("4000"), new Country("Australia"));

    private static Customer CreateCustomer(CustomerId? id = null, string postCode = "3000", string country = "Australia",
        string phone = VictorianLandline, string fax = VictorianLandline)
    {
        var address = Address.Create("Obere Str. 57", "Berlin", "NA", new PostCode(postCode), new Country(country));

        return Customer.Create(
            id ?? CustomerId.From("ALFKI"),
            "Alfreds Futterkiste",
            "Maria Anders",
            "Sales Representative",
            address,
            new Phone(phone),
            new Phone(fax)).Value;
    }
}
