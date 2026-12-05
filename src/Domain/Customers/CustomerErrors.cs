namespace Northwind.Domain.Customers;

public static class CustomerErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Customer.NotFound",
        "Customer is not found");

    public static readonly Error AlreadyExists = Error.Conflict(
        "Customer.AlreadyExists",
        "A customer with this ID already exists.");

    public static readonly Error HasOrders = Error.Conflict(
        "Customer.HasOrders",
        "There are existing orders associated with this customer.");

    // NOTE: The code is the property name, so the error is returned as a 400 validation problem keyed by 'Phone'
    public static readonly Error PhoneNotInQueensland = Error.Validation(
        "Phone",
        "Queensland customers must have a Queensland phone number.");

    // NOTE: The code is the property name, so the error is returned as a 400 validation problem keyed by 'Fax'
    public static readonly Error FaxNotInQueensland = Error.Validation(
        "Fax",
        "Queensland customers must have a Queensland fax number.");
}
