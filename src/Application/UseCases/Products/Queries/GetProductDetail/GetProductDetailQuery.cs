using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Products;

namespace Northwind.Application.UseCases.Products.Queries.GetProductDetail;

public record GetProductDetailQuery(int Id) : IRequest<ErrorOr<ProductDetailVm>>;

public class ProductDetailVm
{
    public int ProductId { get; init; }

    public required string ProductName { get; init; }

    public decimal? UnitPrice { get; init; }

    public int? SupplierId { get; init; }

    public required string SupplierCompanyName { get; init; }

    public int? CategoryId { get; init; }

    public required string CategoryName { get; init; }

    public bool Discontinued { get; init; }

    public bool EditEnabled { get; init; }

    public bool DeleteEnabled { get; init; }
}

internal sealed class GetProductDetailQueryHandler(INorthwindDbContext dbContext)
    : IRequestHandler<GetProductDetailQuery, ErrorOr<ProductDetailVm>>
{
    public async Task<ErrorOr<ProductDetailVm>> Handle(GetProductDetailQuery request,
        CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .WithSpecification(ProductSpec.ById(ProductId.From(request.Id)))
            .Select(p => new ProductDetailVm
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
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return ProductErrors.NotFound;

        return product;
    }
}
