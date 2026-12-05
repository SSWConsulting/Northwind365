using Northwind.Application.UseCases.Customers.EventHandlers;

namespace Northwind.Application.Common.Interfaces;

public interface INotificationService
{
    Task SendAsync(MessageDto message);
}
