using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.Application.UseCases.Products.Commands.UpdateProduct;

public record UpdateProductCommand(int ProductId, string ProductName, decimal? UnitPrice, int? SupplierId,
    int? CategoryId, bool Discontinued) : IRequest<ErrorOr<Success>>;

internal sealed class UpdateProductCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<UpdateProductCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await dbContext.Products
            .WithSpecification(ProductSpec.ById(ProductId.From(request.ProductId)))
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return ProductErrors.NotFound;

        var categoryId = request.CategoryId is { } category ? CategoryId.From(category) : (CategoryId?)null;
        var supplierId = request.SupplierId is { } supplier ? SupplierId.From(supplier) : (SupplierId?)null;

        var missingReferences = await dbContext.FindMissingAsync(categoryId, supplierId, cancellationToken);
        if (missingReferences.Count > 0)
            return missingReferences;

        product.UpdateProduct(
            request.ProductName,
            categoryId,
            supplierId,
            request.UnitPrice,
            request.Discontinued);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}

internal sealed class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.ProductName).NotEmpty().MaximumLength(Product.ProductNameMaxLength);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(Product.UnitPriceMax);
    }
}
