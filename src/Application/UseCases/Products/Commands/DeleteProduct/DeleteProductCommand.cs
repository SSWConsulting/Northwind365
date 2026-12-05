using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;

namespace Northwind.Application.UseCases.Products.Commands.DeleteProduct;

public record DeleteProductCommand(int Id) : IRequest<ErrorOr<Success>>;

internal sealed class DeleteProductCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<DeleteProductCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        var productId = ProductId.From(request.Id);

        var product = await dbContext.Products
            .WithSpecification(ProductSpec.ById(productId))
            .FirstOrDefaultAsync(cancellationToken);

        if (product is null)
            return ProductErrors.NotFound;

        var hasOrders = await dbContext.Orders
            .WithSpecification(OrderSpec.ContainingProduct(productId))
            .AnyAsync(cancellationToken);

        if (hasOrders)
            return ProductErrors.HasOrders;

        dbContext.Products.Remove(product);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
