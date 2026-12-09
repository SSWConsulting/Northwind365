using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.Application.UseCases.Products.Commands.CreateProduct;

public record CreateProductCommand(string ProductName, decimal? UnitPrice, int? SupplierId, int? CategoryId,
    bool Discontinued) : IRequest<ErrorOr<int>>;

internal sealed class CreateProductCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<CreateProductCommand, ErrorOr<int>>
{
    public async Task<ErrorOr<int>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var categoryId = request.CategoryId is { } category ? CategoryId.From(category) : (CategoryId?)null;
        var supplierId = request.SupplierId is { } supplier ? SupplierId.From(supplier) : (SupplierId?)null;

        var missingReferences = await dbContext.FindMissingAsync(categoryId, supplierId, cancellationToken);
        if (missingReferences.Count > 0)
            return missingReferences;

        var product = Product.Create(
            request.ProductName,
            categoryId,
            supplierId,
            request.UnitPrice,
            request.Discontinued);

        dbContext.Products.Add(product);

        await dbContext.SaveChangesAsync(cancellationToken);

        return product.Id.Value;
    }
}

internal sealed class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.ProductName).NotEmpty().MaximumLength(Product.ProductNameMaxLength);
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0).LessThanOrEqualTo(Product.UnitPriceMax);
    }
}
