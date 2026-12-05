using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers.Queries.GetCustomerDetail;

public record GetCustomerDetailQuery(string Id) : IRequest<ErrorOr<CustomerDetailVm>>;

public class CustomerDetailVm
{
    public required string Id { get; init; }
    public required string Address { get; init; }
    public required string City { get; init; }
    public required string CompanyName { get; init; }
    public required string ContactName { get; init; }
    public required string ContactTitle { get; init; }
    public required string Country { get; init; }
    public required string Fax { get; init; }
    public required string Phone { get; init; }
    public required string PostalCode { get; init; }
    public required string Region { get; init; }
}

internal sealed class GetCustomerDetailQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetCustomerDetailQuery, ErrorOr<CustomerDetailVm>>
{
    public async Task<ErrorOr<CustomerDetailVm>> Handle(GetCustomerDetailQuery request,
        CancellationToken cancellationToken)
    {
        var customerId = CustomerId.From(request.Id);

        var customer = await dbContext.Customers
            .Where(c => c.Id == customerId)
            .Select(c => new CustomerDetailVm
            {
                Id = c.Id.Value,
                Address = c.Address.Line1,
                City = c.Address.City,
                CompanyName = c.CompanyName,
                ContactName = c.ContactName,
                ContactTitle = c.ContactTitle,
                Country = c.Address.Country.Name,
                Fax = c.Fax.Number,
                Phone = c.Phone.Number,
                PostalCode = c.Address.PostalCode.Number,
                Region = c.Address.Region
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (customer is null)
            return CustomerErrors.NotFound;

        return customer;
    }
}
