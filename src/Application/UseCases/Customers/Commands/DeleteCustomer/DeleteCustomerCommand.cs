using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers.Commands.DeleteCustomer;

public record DeleteCustomerCommand(string Id) : IRequest<ErrorOr<Success>>;

internal sealed class DeleteCustomerCommandHandler(INorthwindDbContext dbContext)
    : IRequestHandler<DeleteCustomerCommand, ErrorOr<Success>>
{
    public async Task<ErrorOr<Success>> Handle(DeleteCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers
            .WithSpecification(CustomerSpec.ById(CustomerId.From(request.Id)))
            .FirstOrDefaultAsync(cancellationToken);

        if (customer is null)
            return CustomerErrors.NotFound;

        if (!customer.CanDelete())
            return CustomerErrors.HasOrders;

        dbContext.Customers.Remove(customer);

        await dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}

internal sealed class DeleteCustomerCommandValidator : AbstractValidator<DeleteCustomerCommand>
{
    public DeleteCustomerCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty().MaximumLength(Customer.IdMaxLength);
    }
}
