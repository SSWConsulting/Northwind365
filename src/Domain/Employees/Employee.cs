using Northwind.Domain.Common;
using Northwind.Domain.Orders;
using Northwind.Domain.Territories;

namespace Northwind.Domain.Employees;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct EmployeeId;

public class Employee : AggregateRoot<EmployeeId>
{
    public const int LastNameMaxLength = 20;
    public const int FirstNameMaxLength = 10;
    public const int TitleMaxLength = 50;
    public const int TitleOfCourtesyMaxLength = 25;
    public const int HomePhoneMaxLength = 24;
    public const int ExtensionMaxLength = 4;
    public const int PhotoPathMaxLength = 255;

    public string? UserId { get; private set; }
    public string LastName { get; private set; } = null!;
    public string FirstName { get; private set; } = null!;
    public string Title { get; private set; } = null!;
    public string TitleOfCourtesy { get; private set; } = null!;
    public DateTime? BirthDate { get; private set; }
    public DateTime? HireDate { get; private set; }
    public Address Address { get; private set; } = null!;
    public string HomePhone { get; private set; } = null!;
    public string Extension { get; private set; } = null!;
    public byte[] Photo { get; private set; } = null!;
    public string Notes { get; private set; } = null!;
    public EmployeeId? ReportsTo { get; private set; }
    public string PhotoPath { get; private set; } = null!;

    public Employee Manager { get; private set; } = null!;

    private readonly List<Territory> _territories = [];
    public IEnumerable<Territory> Territories => _territories.AsReadOnly();

    private readonly List<Employee> _directReports = [];
    public IEnumerable<Employee> DirectReports => _directReports.AsReadOnly();

    private readonly List<Order> _orders = [];
    public IEnumerable<Order> Orders => _orders.AsReadOnly();

    private Employee()
    {
    }

    public static Employee Create(DateTime birthDate, Address address, string extension, string firstName,
        string homePhone, DateTime hireDate, string lastName, string notes, string photoPath, byte[] photo,
        string title, string titleOfCourtesy, IEnumerable<Territory> territories)
    {
        // Null is tolerated, as it was before the length guards
        if (extension is not null)
            ThrowIfGreaterThan(extension.Length, ExtensionMaxLength, nameof(extension));

        if (firstName is not null)
            ThrowIfGreaterThan(firstName.Length, FirstNameMaxLength, nameof(firstName));

        if (homePhone is not null)
            ThrowIfGreaterThan(homePhone.Length, HomePhoneMaxLength, nameof(homePhone));

        if (lastName is not null)
            ThrowIfGreaterThan(lastName.Length, LastNameMaxLength, nameof(lastName));

        if (photoPath is not null)
            ThrowIfGreaterThan(photoPath.Length, PhotoPathMaxLength, nameof(photoPath));

        if (title is not null)
            ThrowIfGreaterThan(title.Length, TitleMaxLength, nameof(title));

        if (titleOfCourtesy is not null)
            ThrowIfGreaterThan(titleOfCourtesy.Length, TitleOfCourtesyMaxLength, nameof(titleOfCourtesy));

        var employee = new Employee
        {
            BirthDate = birthDate,
            Address = address,
            Extension = extension!,
            FirstName = firstName!,
            HomePhone = homePhone!,
            HireDate = hireDate,
            LastName = lastName!,
            Notes = notes,
            PhotoPath = photoPath!,
            Photo = photo,
            Title = title!,
            TitleOfCourtesy = titleOfCourtesy!,
        };

        employee._territories.AddRange(territories);

        return employee;
    }

    public void UpdateUserId(string? userId)
    {
        ThrowIfNullOrWhiteSpace(userId);
        UserId = userId;
    }
}
