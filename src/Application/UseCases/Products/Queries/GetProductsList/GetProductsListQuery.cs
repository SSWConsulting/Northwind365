using Northwind.Application.Common.Interfaces;

namespace Northwind.Application.UseCases.Products.Queries.GetProductsList;

public record GetProductsListQuery : IRequest<ProductsListVm>;

public class ProductsListVm
{
    public required IList<ProductDto> Products { get; init; }

    public bool CreateEnabled { get; set; }
}

public class ProductDto
{
    public int ProductId { get; init; }

    public required string ProductName { get; init; }

    public decimal? UnitPrice { get; init; }

    public int? SupplierId { get; init; }

    public required string SupplierCompanyName { get; init; }

    public int? CategoryId { get; init; }

    public required string CategoryName { get; init; }

    public bool Discontinued { get; init; }
}

internal sealed class GetProductsListQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetProductsListQuery, ProductsListVm>
{
    public async Task<ProductsListVm> Handle(GetProductsListQuery request, CancellationToken cancellationToken)
    {
        var products = await dbContext.Products
            .OrderBy(p => p.ProductName)
            .Select(p => new ProductDto
            {
                ProductId = p.Id.Value,
                ProductName = p.ProductName,
                UnitPrice = p.UnitPrice,
                SupplierId = p.SupplierId == null ? null : p.SupplierId.Value.Value,
                SupplierCompanyName = p.Supplier != null ? p.Supplier.CompanyName : string.Empty,
                CategoryId = p.CategoryId == null ? null : p.CategoryId.Value.Value,
                CategoryName = p.Category != null ? p.Category.CategoryName : string.Empty,
                Discontinued = p.Discontinued
            })
            .ToListAsync(cancellationToken);

        var vm = new ProductsListVm
        {
            Products = products,
            CreateEnabled = true // TODO: Set based on user permissions.
        };

        return vm;
    }
}
