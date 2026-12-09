using Northwind.Infrastructure.Identity;

namespace MigrationService.Initializers;

public class NorthwindIdentityDbContextInitializer(NorthwindIdentityDbContext dbContext)
    : DbContextInitializerBase<NorthwindIdentityDbContext>(dbContext);
