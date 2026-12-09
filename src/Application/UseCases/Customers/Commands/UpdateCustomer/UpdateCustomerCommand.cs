using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers.Commands.UpdateCustomer;

public record UpdateCustomerCommand(string Id, string Address, string City, string CompanyName, string ContactName,
    string ContactTitle, string Country, string Fax, string Phone, string PostalCode, string Region)
    : IRequest<ErrorOr<Success>>;

internal sealed class UpdateCustomerCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<UpdateCustomerCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers
            .WithSpecification(CustomerSpec.ById(CustomerId.From(request.Id)))
            .FirstOrDefaultAsync(cancellationToken);

        if (customer is null)
            return CustomerErrors.NotFound;

        customer.UpdateAddress(Address.Create(request.Address, request.City, request.Region,
            new PostCode(request.PostalCode), new Country(request.Country)));
        customer.UpdateContact(request.ContactName, request.ContactTitle);

        var phoneResult = customer.UpdatePhone(new Phone(request.Phone));
        var faxResult = customer.UpdateFax(new Phone(request.Fax));

        List<Error> errors = [.. phoneResult.ErrorsOrEmptyList, .. faxResult.ErrorsOrEmptyList];
        if (errors.Count > 0)
            return errors;

        customer.UpdateCompanyName(request.CompanyName);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}

internal sealed class UpdateCustomerCommandValidator : AbstractValidator<UpdateCustomerCommand>
{
    public UpdateCustomerCommandValidator()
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
