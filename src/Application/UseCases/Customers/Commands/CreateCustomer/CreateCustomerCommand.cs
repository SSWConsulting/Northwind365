using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers.Commands.CreateCustomer;

public record CreateCustomerCommand(string Id, string Address, string City, string CompanyName, string ContactName,
    string ContactTitle, string Country, string Fax, string Phone, string PostalCode, string Region)
    : IRequest<ErrorOr<Success>>, ICustomerCommand;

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

// The rules are in CustomerCommandValidator, shared with the update command
internal sealed class CreateCustomerCommandValidator : CustomerCommandValidator<CreateCustomerCommand>;
