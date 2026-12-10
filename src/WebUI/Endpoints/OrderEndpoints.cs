using MediatR;
using Northwind.Application.UseCases.Orders.Queries.GetOrdersList;
using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        // Orders carry customer data, so the whole group requires a login
        var group = app
            .MapApiGroup("orders")
            .RequireAuthorization();

        group
            .MapGet("/", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetOrdersListQuery(), ct);
                return TypedResults.Ok(result);
            })
            .WithName("GetOrdersList")
            .ProducesGet<OrdersListVm>();
    }
}
