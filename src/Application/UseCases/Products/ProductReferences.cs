using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.Application.UseCases.Products;

internal static class ProductReferences
{
    /// <summary>
    /// Checks that the category and supplier a product points at exist, so a missing one is a 400 keyed by
    /// 'CategoryId' or 'SupplierId' rather than a foreign key violation (500) on save.
    /// </summary>
    public static async Task<List<Error>> FindMissingAsync(this INorthwindDbContext dbContext, CategoryId? categoryId,
        SupplierId? supplierId, CancellationToken cancellationToken)
    {
        List<Error> errors = [];

        if (categoryId is { } category &&
            !await dbContext.Categories.AnyAsync(c => c.Id == category, cancellationToken))
            errors.Add(ProductErrors.CategoryNotFound);

        if (supplierId is { } supplier &&
            !await dbContext.Suppliers.AnyAsync(s => s.Id == supplier, cancellationToken))
            errors.Add(ProductErrors.SupplierNotFound);

        return errors;
    }
}
