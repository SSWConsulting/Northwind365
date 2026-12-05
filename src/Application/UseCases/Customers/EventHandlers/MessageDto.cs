namespace Northwind.Application.UseCases.Customers.EventHandlers;

public record MessageDto(string From, string To, string Subject, string Body);
