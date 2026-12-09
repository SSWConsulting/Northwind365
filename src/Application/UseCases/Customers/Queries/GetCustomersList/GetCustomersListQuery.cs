using Northwind.Application.Common.Interfaces;

namespace Northwind.Application.UseCases.Customers.Queries.GetCustomersList;

public record GetCustomersListQuery : IRequest<CustomersListVm>;

public class CustomersListVm
{
    public required IList<CustomerLookupDto> Customers { get; init; }
}

public class CustomerLookupDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
}

internal sealed class GetCustomersListQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetCustomersListQuery, CustomersListVm>
{
    public async Task<CustomersListVm> Handle(GetCustomersListQuery request, CancellationToken cancellationToken)
    {
        var customers = await dbContext.Customers
            .Select(c => new CustomerLookupDto { Id = c.Id.Value, Name = c.CompanyName })
            .ToListAsync(cancellationToken);

        return new CustomersListVm { Customers = customers };
    }
}
