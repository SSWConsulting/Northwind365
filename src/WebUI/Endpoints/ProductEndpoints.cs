using MediatR;
using Northwind.Application.UseCases.Products.Commands.CreateProduct;
using Northwind.Application.UseCases.Products.Commands.DeleteProduct;
using Northwind.Application.UseCases.Products.Commands.UpdateProduct;
using Northwind.Application.UseCases.Products.Queries.GetProductDetail;
using Northwind.Application.UseCases.Products.Queries.GetProductsFile;
using Northwind.Application.UseCases.Products.Queries.GetProductsList;
using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.Endpoints;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this WebApplication app)
    {
        // Writes require a login; the read endpoints opt out below, so a new endpoint is protected by default
        var group = app
            .MapApiGroup("products")
            .RequireAuthorization();

        group
            .MapGet("/", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetProductsListQuery(), ct);
                return TypedResults.Ok(result);
            })
            .WithName("GetProductsList")
            .AllowAnonymous()
            .ProducesGet<ProductsListVm>();

        group
            .MapGet("/download", async (ISender sender, CancellationToken ct) =>
            {
                var file = await sender.Send(new GetProductsFileQuery(), ct);
                return TypedResults.File(file.Content, file.ContentType, file.FileName);
            })
            .WithName("GetProductsCsv")
            .AllowAnonymous()
            .ProducesCsvFile();

        group
            .MapGet("/{id}", async (int id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetProductDetailQuery(id), ct);
                return result.Match(product => TypedResults.Ok(product), CustomResult.Problem);
            })
            .WithName("GetProductDetail")
            .AllowAnonymous()
            .ProducesGet<ProductDetailVm>();

        group
            .MapPost("/", async (CreateProductCommand command, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(command, ct);
                return result.Match(id => TypedResults.Created((string?)null, id), CustomResult.Problem);
            })
            .WithName("CreateProduct")
            .ProducesPost<int>();

        group
            .MapPut("/", async (UpdateProductCommand command, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(command, ct);
                return result.Match(_ => TypedResults.NoContent(), CustomResult.Problem);
            })
            .WithName("UpdateProduct")
            .ProducesPut();

        group
            .MapDelete("/{id}", async (int id, ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new DeleteProductCommand(id), ct);
                return result.Match(_ => TypedResults.NoContent(), CustomResult.Problem);
            })
            .WithName("DeleteProduct")
            .ProducesDelete()
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
