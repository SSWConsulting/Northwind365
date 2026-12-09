using Northwind.Domain.Common;
using Northwind.Domain.Employees;

namespace Northwind.Domain.UnitTests.Employees;

public class EmployeeTests
{
    [Fact]
    public void Create_GivenMaximumLengths_Succeeds()
    {
        var employee = CreateEmployee();

        employee.Extension.Should().HaveLength(4);
        employee.FirstName.Should().HaveLength(10);
        employee.HomePhone.Should().HaveLength(24);
        employee.LastName.Should().HaveLength(20);
        employee.PhotoPath.Should().HaveLength(255);
        employee.Title.Should().HaveLength(50);
        employee.TitleOfCourtesy.Should().HaveLength(25);
    }

    [Theory]
    [InlineData("extension")]
    [InlineData("firstName")]
    [InlineData("homePhone")]
    [InlineData("lastName")]
    [InlineData("photoPath")]
    [InlineData("title")]
    [InlineData("titleOfCourtesy")]
    public void Create_GivenValueTooLong_Throws(string parameterName)
    {
        var act = () => CreateEmployee(parameterName);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName(parameterName);
    }

    [Fact]
    public void Create_GivenNulls_Succeeds()
    {
        var act = () => Employee.Create(new DateTime(1970, 1, 1), CreateAddress(), null!, null!, null!,
            new DateTime(2020, 1, 1), null!, "Notes", null!, [], null!, null!, []);

        act.Should().NotThrow();
    }

    // Every value at its maximum length, except the one named, which is one character too long
    private static Employee CreateEmployee(string? tooLong = null)
    {
        string Value(string parameterName, int maxLength) =>
            new('a', parameterName == tooLong ? maxLength + 1 : maxLength);

        return Employee.Create(new DateTime(1970, 1, 1), CreateAddress(),
            Value("extension", Employee.ExtensionMaxLength), Value("firstName", Employee.FirstNameMaxLength),
            Value("homePhone", Employee.HomePhoneMaxLength), new DateTime(2020, 1, 1),
            Value("lastName", Employee.LastNameMaxLength), "Notes", Value("photoPath", Employee.PhotoPathMaxLength),
            [], Value("title", Employee.TitleMaxLength), Value("titleOfCourtesy", Employee.TitleOfCourtesyMaxLength),
            []);
    }

    private static Address CreateAddress() =>
        Address.Create("1 Queen Street", "Brisbane", "QLD", new PostCode("4000"), new Country("Australia"));
}
