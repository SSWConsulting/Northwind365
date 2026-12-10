using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Orders;

namespace Northwind.Application.UseCases.Orders.Queries.GetOrdersList;

public record GetOrdersListQuery : IRequest<OrdersListVm>;

public class OrdersListVm
{
    public required IList<OrderDto> Orders { get; init; }
}

public class OrderDto
{
    public int OrderId { get; init; }

    public required string CustomerId { get; init; }

    public required string CustomerName { get; init; }

    public DateTime? OrderDate { get; init; }

    public DateTime? ShippedDate { get; init; }

    public int LineCount { get; init; }

    /// <summary>
    /// Sum of unit price x quantity less the line discount, over all lines. Freight is not included.
    /// SQL Server works this out in <c>money</c>, so the discount multiplier (1 - discount) is rounded to
    /// four decimal places: exact for discounts such as 0.125, not for more than four decimals. The discount
    /// is stored as a <c>real</c> (single precision).
    /// </summary>
    public decimal Total { get; init; }
}

internal sealed class GetOrdersListQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetOrdersListQuery, OrdersListVm>
{
    public async Task<OrdersListVm> Handle(GetOrdersListQuery request, CancellationToken cancellationToken)
    {
        // One query: the customer name is a join and the line count and total are subqueries
        var orders = await dbContext.Orders
            .WithSpecification(OrderSpec.NewestFirst())
            .Select(o => new OrderDto
            {
                OrderId = o.Id.Value,
                CustomerId = o.CustomerId.Value,
                CustomerName = o.Customer.CompanyName,
                OrderDate = o.OrderDate,
                ShippedDate = o.ShippedDate,
                LineCount = o.OrderDetails.Count(),
                Total = o.OrderDetails.Sum(d => d.UnitPrice * d.Quantity * (decimal)(1 - d.Discount))
            })
            .ToListAsync(cancellationToken);

        return new OrdersListVm { Orders = orders };
    }
}
