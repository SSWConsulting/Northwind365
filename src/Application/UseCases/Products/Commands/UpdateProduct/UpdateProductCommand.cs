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

        product.UpdateProduct(
            request.ProductName,
            request.CategoryId is { } categoryId ? CategoryId.From(categoryId) : null,
            request.SupplierId is { } supplierId ? SupplierId.From(supplierId) : null,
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
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
    }
}
