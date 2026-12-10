using Bogus;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Domain.Employees;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Regions;
using Northwind.Domain.Shipping;
using Northwind.Domain.Supplying;
using Northwind.Domain.Territories;
using Northwind.Infrastructure.Persistence;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace MigrationService.Initializers;

[SuppressMessage("ReSharper", "ClassNeverInstantiated.Global")]
public class NorthwindDbContextInitializer(ILogger<NorthwindDbContextInitializer> logger, NorthwindDbContext dbContext,
    IUserManager userManager) : DbContextInitializerBase<NorthwindDbContext>(dbContext)
{
    public const int NumCategories = 5;
    public const int NumRegions = 4;
    public const int NumTerritoriesPerRegion = 5;
    public const int NumCustomers = 10;
    public const int NumEmployees = 50;
    public const int NumShippers = 3;
    public const int NumSuppliers = 5;
    public const int NumProducts = 20;
    public const int NumOrders = 50;
    public const int MinEmployeeTerritories = 2;
    public const int MaxEmployeeTerritories = 10;
    public const int MinOrderDetails = 1;
    public const int MaxOrderDetails = 10;

    // Serialises seeding across processes, such as a staging slot and production starting together against one database
    private const string SeedLockResource = "Northwind.SeedData";
    private static readonly TimeSpan SeedLockTimeout = TimeSpan.FromMinutes(5);

    // NOTE: Consider splitting data between static and sample data
    public async Task SeedDataAsync(CancellationToken cancellationToken = default)
    {
        // The lock belongs to the SQL session, so the connection stays open from acquiring the lock to releasing it.
        // EF Core leaves a connection it did not open as it is: every query and SaveChanges below runs on it.
        await DbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await AcquireSeedLockAsync(cancellationToken);
            try
            {
                // don't be random, be consistent! otherwise this may generate names etc that are too big for DB columns
                Randomizer.Seed = new Random(420);

                // Each step skips a table that already has rows and saves in one SaveChanges (one transaction), so a run
                // that stopped part-way, or one that waited for the lock while another seeded, carries on where it stopped
                await SeedCustomersAsync(cancellationToken);
                await SeedCategoriesAsync(cancellationToken);
                await SeedRegionsAsync(cancellationToken);
                await SeedTerritoriesAsync(cancellationToken);
                await SeedEmployeesAsync(cancellationToken);
                await SeedShippersAsync(cancellationToken);
                await SeedSuppliersAsync(cancellationToken);
                await SeedProductsAsync(cancellationToken);
                await SeedOrdersAsync(cancellationToken);
                await SeedUsersAsync(cancellationToken);
            }
            catch (Exception e)
            {
                logger.LogError(e, "An error occurred while seeding the database");
                throw;
            }
            finally
            {
                await ReleaseSeedLockAsync();
            }
        }
        finally
        {
            await DbContext.Database.CloseConnectionAsync();
        }
    }

    private async Task AcquireSeedLockAsync(CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var resource = new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = SeedLockResource };
        var timeout = new SqlParameter("@timeout", SqlDbType.Int) { Value = (int)SeedLockTimeout.TotalMilliseconds };

        // The command must be allowed to wait as long as the lock does
        var previousTimeout = DbContext.Database.GetCommandTimeout();
        DbContext.Database.SetCommandTimeout(SeedLockTimeout + TimeSpan.FromSeconds(30));
        try
        {
            await DbContext.Database.ExecuteSqlRawAsync(
                "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = @timeout",
                [result, resource, timeout],
                cancellationToken);
        }
        finally
        {
            DbContext.Database.SetCommandTimeout(previousTimeout);
        }

        // 0: granted, 1: granted after waiting; negative: timeout (-1), cancelled (-2), deadlock victim (-3), error (-999)
        var status = (int)result.Value;
        if (status < 0)
            throw new InvalidOperationException(
                $"Could not take the '{SeedLockResource}' lock within {SeedLockTimeout} (sp_getapplock returned {status}). " +
                "Another instance may still be seeding the database.");
    }

    private async Task ReleaseSeedLockAsync()
    {
        try
        {
            // Not cancellable: the lock is released even when seeding was cancelled
            await DbContext.Database.ExecuteSqlRawAsync(
                "EXEC sp_releaseapplock @Resource = @resource, @LockOwner = 'Session'",
                new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = SeedLockResource });
        }
        catch (Exception e) when (e is DbException or InvalidOperationException)
        {
            // A broken connection ends the session, which releases the lock; do not hide the original error
            logger.LogWarning(e, "Could not release the {Resource} lock", SeedLockResource);
        }
    }

    private async Task SeedCustomersAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Customers.Any())
            return;

        var faker = new Faker<Customer>().CustomInstantiator(f =>
        {
            // Generated in the same order as before, and values longer than a domain limit are truncated to it.
            // With the current seed no customer lands in Queensland; if one did, the fallback below would draw two
            // more random values and the data seeded after it would differ
            var id = CustomerId.From(f.Commerce.Ean8());
            var companyName = f.Company.CompanyName(0).Truncate(Customer.CompanyNameMaxLength);
            var contactName = f.Name.FullName();
            var contactTitle = f.Name.JobTitle();
            var address = _addressFaker.Generate();

            var customer = Customer.Create(id, companyName, contactName, contactTitle, address,
                new Phone(f.Phone.PhoneNumber()), new Phone(f.Phone.PhoneNumber()));

            // A random address can land in Queensland (Australia, 4xxx postcode), where the domain requires
            // Queensland landlines; give those customers 07 numbers rather than fail the seed
            if (customer.IsError)
                customer = Customer.Create(id, companyName, contactName, contactTitle, address,
                    new Phone(f.Phone.PhoneNumber("07 #### ####")), new Phone(f.Phone.PhoneNumber("07 #### ####")));

            return customer.Value;
        });

        var customers = faker.Generate(NumCustomers);
        await DbContext.Customers.AddRangeAsync(customers, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }


    private async Task SeedCategoriesAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Categories.Any())
            return;

        var faker = new Faker<Category>()
            .CustomInstantiator(f => Category.Create
            (
                f.Commerce.Categories(1)[0],
                f.Lorem.Sentence(10),
                // TODO: Replace with Image URL
                f.Random.Bytes(5)
            ));

        var categories = faker.Generate(NumCategories);
        await DbContext.Categories.AddRangeAsync(categories, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedRegionsAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Region.Any())
            return;

        var regions = new[]
        {
            Region.Create("Eastern"), Region.Create("Western"), Region.Create("Northern"),
            Region.Create("Southern"),
        };

        DbContext.Region.AddRange(regions);

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedTerritoriesAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Territories.Any())
            return;

        var faker = new Faker();

        foreach (var region in await DbContext.Region.ToListAsync(cancellationToken: cancellationToken))
        {
            for (var i = 0; i < NumTerritoriesPerRegion; i++)
            {
                var territoryId = TerritoryId.From(faker.Commerce.Ean8());
                var regionId = region.Id;
                var territoryDescription = faker.Lorem.Sentence(3);
                var territory = Territory.Create(territoryId, regionId, territoryDescription);

                DbContext.Territories.Add(territory);
            }
        }

        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private readonly Faker<Address> _addressFaker = new Faker<Address>()
        .CustomInstantiator(f => Address.Create(
            f.Address.StreetAddress().Truncate(Address.Line1MaxLength),
            f.Address.City().Truncate(Address.CityMaxLength),
            f.Address.State().Truncate(Address.RegionMaxLength),
            new PostCode(f.Address.ZipCode().Truncate(PostCode.NumberMaxLength)),
            new Country(f.Address.Country().Truncate(Country.NameMaxLength))
            ));

    private async Task SeedEmployeesAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Employees.Any())
            return;

        var territories = await DbContext.Territories.ToListAsync(cancellationToken);

        var faker = new Faker<Employee>()
            .CustomInstantiator(f => Employee.Create
            (
                f.Date.Past(50),
                _addressFaker.Generate(),
                f.Random.ReplaceNumbers("####"),
                f.Name.FirstName().Left(Employee.FirstNameMaxLength),
                f.Phone.PhoneNumber(),
                f.Date.Past(10),
                f.Name.LastName(),
                f.Lorem.Sentence(10),
                f.Image.PicsumUrl(),
                f.Random.Bytes(5),
                f.Name.JobTitle(),
                f.Name.Prefix(),
                f.PickRandom(territories, f.Random.Int(MinEmployeeTerritories, MaxEmployeeTerritories))
            ));

        var employees = faker.Generate(NumEmployees);
        await DbContext.Employees.AddRangeAsync(employees, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedShippersAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Shippers.Any())
            return;

        var faker = new Faker<Shipper>().CustomInstantiator(f => Shipper.Create
        (
            f.Company.CompanyName().Truncate(Shipper.CompanyNameMaxLength),
            f.Phone.PhoneNumber()
        ));

        var shippers = faker.Generate(NumShippers);
        await DbContext.Shippers.AddRangeAsync(shippers, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedSuppliersAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Suppliers.Any())
            return;

        var faker = new Faker<Supplier>().CustomInstantiator(f => Supplier.Create
        (
            f.Company.CompanyName().Truncate(Supplier.CompanyNameMaxLength),
            f.Name.FullName(),
            f.Name.JobTitle(),
            _addressFaker.Generate(),
            f.Phone.PhoneNumber(),
            f.Phone.PhoneNumber(),
            f.Internet.Url()
        ));

        var suppliers = faker.Generate(NumSuppliers);
        await DbContext.Suppliers.AddRangeAsync(suppliers, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedProductsAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Products.Any())
            return;

        var suppliers = await DbContext.Suppliers.ToListAsync(cancellationToken: cancellationToken);
        var categories = await DbContext.Categories.ToListAsync(cancellationToken: cancellationToken);

        var faker = new Faker<Product>().CustomInstantiator(f =>
        {
            var product = Product.Create
            (
                f.Commerce.ProductName().Truncate(Product.ProductNameMaxLength),
                f.PickRandom(categories).Id,
                f.PickRandom(suppliers).Id,
                f.Random.Decimal(1, 100),
                f.Random.Bool()
            );

            product.UpdateQuantityPerUnit(f.Lorem.Sentence(2).Truncate(Product.QuantityPerUnitMaxLength));
            product.UpdateUnitsInStock(f.Random.Short(1, 100));
            product.UpdateUnitsOnOrder(f.Random.Short(1, 100));
            product.UpdateReorderLevel(f.Random.Short(1, 100));

            return product;
        });

        var products = faker.Generate(NumProducts);
        await DbContext.Products.AddRangeAsync(products, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedOrdersAsync(CancellationToken cancellationToken)
    {
        if (DbContext.Orders.Any())
            return;

        var customer = await DbContext.Customers.ToListAsync(cancellationToken: cancellationToken);
        var employees = await DbContext.Employees.ToListAsync(cancellationToken: cancellationToken);
        var shippers = await DbContext.Shippers.ToListAsync(cancellationToken: cancellationToken);
        var products = await DbContext.Products.ToListAsync(cancellationToken: cancellationToken);

        var faker = new Faker<Order>().CustomInstantiator(f => Order.Create
        (
            f.PickRandom(customer).Id,
            f.PickRandom(employees).Id,
            f.Date.Past(10),
            f.Date.Future(10),
            f.Date.Future(10),
            f.PickRandom(shippers).Id,
            f.Random.Decimal(1, 100),
            f.Company.CompanyName().Truncate(Order.ShipNameMaxLength),
            _addressFaker.Generate()
        ));

        var orders = faker.Generate(NumOrders);
        var randomFaker = new Faker();

        foreach (var order in orders)
        {
            var numOrderDetails = randomFaker.Random.Int(MinOrderDetails, MaxOrderDetails);
            for (var i = 0; i < numOrderDetails; i++)
            {
                var productId = randomFaker.PickRandom(products).Id;
                var unitPrice = randomFaker.Random.Decimal(1, 50);
                var quantity = randomFaker.Random.Short(1, 5);
                var discount = randomFaker.Random.Float(0, 20);
                order.AddOrderDetails(productId, unitPrice, quantity, discount);
            }
        }

        await DbContext.Orders.AddRangeAsync(orders, cancellationToken);
        await DbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedUsersAsync(CancellationToken cancellationToken)
    {
        var employees = await DbContext.Employees
            .Include(e => e.DirectReports)
            .Where(e => e.UserId == null)
            .ToListAsync(cancellationToken);

        if (employees.Count != 0)
        {
            // Users live in the Identity context, so they are saved before the employees below. If a run stopped in
            // between, the next run finds each user by name and links it, instead of leaving the employee without one.
            var linkedUserIds = (await DbContext.Employees
                    .Where(e => e.UserId != null)
                    .Select(e => e.UserId!)
                    .ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal);

            foreach (var employee in employees)
            {
                var userName = $"{employee.FirstName}.{employee.LastName}@northwind".ToLower(CultureInfo.CurrentCulture);
                var userId = await userManager.CreateUserAsync(userName, "Northwind1!")
                             ?? await userManager.FindUserIdByNameAsync(userName);

                // NOTE: CreateUserAsync returns null when the user already exists (or the name is not a valid user name).
                // A user that already belongs to another employee (two employees with the same name) is not shared.
                if (!string.IsNullOrWhiteSpace(userId) && linkedUserIds.Add(userId))
                {
                    employee.UpdateUserId(userId);
                }

                if (employee.DirectReports.Any())
                {
                    // TODO: Add to manager role
                }
            }

            await DbContext.SaveChangesAsync(cancellationToken);
        }
    }
}