using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers.Commands.CreateCustomer;

public record CreateCustomerCommand(string Id, string Address, string City, string CompanyName, string ContactName,
    string ContactTitle, string Country, string Fax, string Phone, string PostalCode, string Region)
    : IRequest<ErrorOr<Success>>;

internal sealed class CreateCustomerCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<CreateCustomerCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customerId = CustomerId.From(request.Id);

        if (await dbContext.Customers.AnyAsync(c => c.Id == customerId, cancellationToken))
            return CustomerErrors.AlreadyExists;

        var customerResult = Customer.Create(
            customerId,
            request.CompanyName,
            request.ContactName,
            request.ContactTitle,
            Address.Create(
                request.Address,
                request.City,
                request.Region,
                new PostCode(request.PostalCode),
                new Country(request.Country)),
            new Phone(request.Phone),
            new Phone(request.Fax));

        if (customerResult.IsError)
            return customerResult.Errors;

        dbContext.Customers.Add(customerResult.Value);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}

internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        // Every field must be present, because every Customers column is NOT NULL. Only the ID and the company
        // name must be non-empty: a customer may have no fax, postal code or region, sent as an empty string
        RuleFor(x => x.Id).NotEmpty().MaximumLength(Customer.IdMaxLength);
        RuleFor(x => x.Address).NotNull().MaximumLength(Address.Line1MaxLength);
        RuleFor(x => x.City).NotNull().MaximumLength(Address.CityMaxLength);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(Customer.CompanyNameMaxLength);
        RuleFor(x => x.ContactName).NotNull().MaximumLength(Customer.ContactNameMaxLength);
        RuleFor(x => x.ContactTitle).NotNull().MaximumLength(Customer.ContactTitleMaxLength);
        RuleFor(x => x.Country).NotNull().MaximumLength(Country.NameMaxLength);
        RuleFor(x => x.Fax).NotNull().MaximumLength(Phone.NumberMaxLength);
        RuleFor(x => x.Phone).NotNull().MaximumLength(Phone.NumberMaxLength);
        RuleFor(x => x.PostalCode).NotNull().MaximumLength(PostCode.NumberMaxLength);
        RuleFor(x => x.Region).NotNull().MaximumLength(Address.RegionMaxLength);
    }
}
