namespace Northwind.Application.Common.Interfaces;

public interface IUserManager
{
    /// <returns>The new user's id, or null when the user was not created (for example because it already exists).</returns>
    Task<string?> CreateUserAsync(string userName, string password);

    /// <returns>The id of the user with this user name, or null when there is none.</returns>
    Task<string?> FindUserIdByNameAsync(string userName);
}
