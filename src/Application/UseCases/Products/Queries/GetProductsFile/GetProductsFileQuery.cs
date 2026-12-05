using Northwind.Application.Common.Interfaces;

namespace Northwind.Application.UseCases.Products.Queries.GetProductsFile;

public sealed record GetProductsFileQuery : IRequest<ProductsFileVm>;

// NOTE: Property order drives the CSV column order
public class ProductRecordDto
{
    public required string Category { get; init; }

    public required string Name { get; init; }

    public decimal? UnitPrice { get; init; }

    public bool Discontinued { get; init; }
}

public class ProductsFileVm
{
    public required string FileName { get; init; }
    public required string ContentType { get; init; }
    public required byte[] Content { get; init; }
}

internal sealed class GetProductsFileQueryHandler(
    INorthwindDbContext dbContext,
    ICsvBuilder fileBuilder,
    TimeProvider timeProvider)
    : IRequestHandler<GetProductsFileQuery, ProductsFileVm>
{
    public async Task<ProductsFileVm> Handle(GetProductsFileQuery request, CancellationToken cancellationToken)
    {
        var records = await dbContext.Products
            .Select(p => new ProductRecordDto
            {
                Category = p.Category != null ? p.Category.CategoryName : string.Empty,
                Name = p.ProductName,
                UnitPrice = p.UnitPrice,
                Discontinued = p.Discontinued
            })
            .ToListAsync(cancellationToken);

        var fileContent = await fileBuilder.GetCsvBytes(records);

        return new ProductsFileVm
        {
            Content = fileContent,
            ContentType = "text/csv",
            FileName = $"{timeProvider.GetUtcNow():yyyy-MM-dd}-Products.csv"
        };
    }
}
