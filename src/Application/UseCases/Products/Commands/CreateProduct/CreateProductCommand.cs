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
        var product = Product.Create(
            request.ProductName,
            request.CategoryId is { } categoryId ? CategoryId.From(categoryId) : null,
            request.SupplierId is { } supplierId ? SupplierId.From(supplierId) : null,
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
        RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
    }
}
