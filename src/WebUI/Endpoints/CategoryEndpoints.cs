using MediatR;
using Northwind.Application.UseCases.Categories.Queries.GetCategoriesList;
using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this WebApplication app)
    {
        var group = app
            .MapApiGroup("categories")
            .RequireAuthorization();

        group
            .MapGet("/", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new GetCategoriesListQuery(), ct);
                return TypedResults.Ok(result);
            })
            .WithName("GetCategoriesList")
            .ProducesGet<CategoriesListVm>();
    }
}
