using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using static Northwind.Application.UseCases.Customers.CustomerValidationRules;

namespace Northwind.Application.UseCases.Customers.Commands.CreateCustomer;

public record CreateCustomerCommand(string Id, string Address, string City, string CompanyName, string ContactName,
    string ContactTitle, string Country, string Fax, string Phone, string PostalCode, string Region)
    : IRequest<ErrorOr<Success>>;

internal sealed class CreateCustomerCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<CreateCustomerCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = Customer.Create(
            CustomerId.From(request.Id),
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

        dbContext.Customers.Add(customer);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}

internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().MaximumLength(IdMaxLength);
        RuleFor(x => x.Address).MaximumLength(AddressMaxLength);
        RuleFor(x => x.City).MaximumLength(CityMaxLength);
        RuleFor(x => x.CompanyName).MaximumLength(CompanyNameMaxLength).NotEmpty();
        RuleFor(x => x.ContactName).MaximumLength(ContactNameMaxLength);
        RuleFor(x => x.ContactTitle).MaximumLength(ContactTitleMaxLength);
        RuleFor(x => x.Country).MaximumLength(CountryMaxLength);
        RuleFor(x => x.Fax).MaximumLength(PhoneMaxLength);
        RuleFor(x => x.Phone).MaximumLength(PhoneMaxLength);
        RuleFor(x => x.PostalCode).NotEmpty().MaximumLength(PostalCodeMaxLength);
        RuleFor(x => x.Region).MaximumLength(RegionMaxLength);
    }
}
