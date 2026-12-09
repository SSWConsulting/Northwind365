using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Northwind.Infrastructure.Identity;

// NOTE: Shares the Northwind database (and its __EFMigrationsHistory table) with NorthwindDbContext
public class NorthwindIdentityDbContext(DbContextOptions<NorthwindIdentityDbContext> options)
    : IdentityDbContext<ApplicationUser>(options);
