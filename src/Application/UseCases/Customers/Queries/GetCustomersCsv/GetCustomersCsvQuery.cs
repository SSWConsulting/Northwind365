using Northwind.Application.Common.Interfaces;

namespace Northwind.Application.UseCases.Customers.Queries.GetCustomersCsv;

public sealed record GetCustomersCsvQuery : IRequest<CustomersCsvVm>;

public class CustomerCsvLookupDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
}

public class CustomersCsvVm
{
    public required byte[] Data { get; set; }
    public required string FileName { get; set; }
    public string ContentType { get; } = "text/csv";
}

internal sealed class GetCustomersCsvQueryHandler(
    INorthwindDbContext dbContext,
    TimeProvider timeProvider,
    ICsvBuilder csvBuilder) : IRequestHandler<GetCustomersCsvQuery, CustomersCsvVm>
{
    public async Task<CustomersCsvVm> Handle(GetCustomersCsvQuery request, CancellationToken cancellationToken)
    {
        var customers = await dbContext.Customers
            .Select(c => new CustomerCsvLookupDto { Id = c.Id.Value, Name = c.CompanyName })
            .ToListAsync(cancellationToken);

        var data = await csvBuilder.GetCsvBytes(customers);

        return new CustomersCsvVm
        {
            Data = data,
            FileName = $"{timeProvider.GetUtcNow():yyyy-MM-dd}-Customers.csv",
        };
    }
}
