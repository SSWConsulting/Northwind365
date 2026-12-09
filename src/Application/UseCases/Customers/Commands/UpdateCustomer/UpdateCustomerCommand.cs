using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using static Northwind.Application.UseCases.Customers.CustomerValidationRules;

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
        RuleFor(x => x.Id).NotEmpty().MaximumLength(IdMaxLength);
        RuleFor(x => x.Address).MaximumLength(AddressMaxLength);
        RuleFor(x => x.City).MaximumLength(CityMaxLength);
        RuleFor(x => x.CompanyName).MaximumLength(CompanyNameMaxLength).NotEmpty();
        RuleFor(x => x.ContactName).MaximumLength(ContactNameMaxLength);
        RuleFor(x => x.ContactTitle).MaximumLength(ContactTitleMaxLength);
        RuleFor(x => x.Country).MaximumLength(CountryMaxLength);
        RuleFor(x => x.Fax).NotEmpty().MaximumLength(PhoneMaxLength);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(PhoneMaxLength);
        RuleFor(x => x.PostalCode).MaximumLength(PostalCodeMaxLength);
        RuleFor(x => x.Region).MaximumLength(RegionMaxLength);
    }
}
