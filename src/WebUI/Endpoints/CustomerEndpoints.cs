using MediatR;
using Microsoft.AspNetCore.Mvc;
using Northwind.Application.UseCases.Customers.Commands.CreateCustomer;
using Northwind.Application.UseCases.Customers.Commands.DeleteCustomer;
using Northwind.Application.UseCases.Customers.Commands.UpdateCustomer;
using Northwind.Application.UseCases.Customers.Queries.GetCustomerDetail;
using Northwind.Application.UseCases.Customers.Queries.GetCustomersCsv;
using Northwind.Application.UseCases.Customers.Queries.GetCustomersList;
using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.Endpoints;

public static class CustomerEndpoints
{
    public static void MapCustomerEndpoints(this WebApplication app)
    {
        var group = app
            .MapApiGroup("customers")
            .RequireAuthorization();

        group
            .MapGet("/", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetCustomersListQuery(), ct);
                return TypedResults.Ok(result);
            })
            .WithName("GetCustomersList")
            .ProducesGet<CustomersListVm>();

        group
            .MapGet("/download", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetCustomersCsvQuery(), ct);
                return TypedResults.File(result.Data, result.ContentType, result.FileName);
            })
            .WithName("GetCustomersCsv")
            .ProducesCsvFile();

        group
            .MapGet("/{id}", async (string id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetCustomerDetailQuery(id), ct);
                return result.Match(customer => TypedResults.Ok(customer), CustomResult.Problem);
            })
            .WithName("GetCustomer")
            .ProducesGet<CustomerDetailVm>();

        group
            .MapPost("/", async ([FromBody] CreateCustomerCommand command, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(command, ct);
                return result.Match(_ => TypedResults.Created(), CustomResult.Problem);
            })
            .WithName("CreateCustomer")
            .ProducesPost()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group
            .MapPut("/{id}", async (string id, [FromBody] UpdateCustomerCommand command, ISender sender,
                CancellationToken ct) =>
            {
                var result = await sender.Send(command with { Id = id }, ct);
                return result.Match(_ => TypedResults.NoContent(), CustomResult.Problem);
            })
            .WithName("UpdateCustomer")
            .ProducesPut();

        group
            .MapDelete("/{id}", async (string id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new DeleteCustomerCommand(id), ct);
                return result.Match(_ => TypedResults.NoContent(), CustomResult.Problem);
            })
            .WithName("DeleteCustomer")
            .ProducesDelete()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
