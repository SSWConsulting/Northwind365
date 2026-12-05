namespace Northwind.Infrastructure;

public static class ConnectionStringNames
{
    // Must match the database resource name in the AppHost (AddDatabase("Northwind", ...)),
    // because Aspire injects the connection string as ConnectionStrings:{resource name}.
    // Both NorthwindDbContext and NorthwindIdentityDbContext use this database.
    public const string Northwind = "Northwind";
}
