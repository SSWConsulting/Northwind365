using Northwind.Application.Common.Interfaces;

namespace Northwind.Application.UseCases.Categories.Queries.GetCategoriesList;

public record GetCategoriesListQuery : IRequest<CategoriesListVm>;

public class CategoriesListVm
{
    public required IList<CategoryLookupDto> Categories { get; init; }
}

public class CategoryLookupDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
}

internal sealed class GetCategoriesListQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetCategoriesListQuery, CategoriesListVm>
{
    public async Task<CategoriesListVm> Handle(GetCategoriesListQuery request, CancellationToken cancellationToken)
    {
        var categories = await dbContext.Categories
            .Select(c => new CategoryLookupDto { Id = c.Id.Value, Name = c.CategoryName })
            .ToListAsync(cancellationToken);

        return new CategoriesListVm { Categories = categories };
    }
}
