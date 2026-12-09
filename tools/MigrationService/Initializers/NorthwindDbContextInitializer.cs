using Bogus;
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

    // NOTE: Consider splitting data between static and sample data
    public async Task SeedDataAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // don't be random, be consistent! otherwise this may generate names etc that are too big for DB columns
            Randomizer.Seed = new Random(420);
            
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
                f.Name.FirstName().Truncate(Employee.FirstNameMaxLength),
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
            foreach (var employee in employees)
            {
                var userName = $"{employee.FirstName}.{employee.LastName}@northwind".ToLower(CultureInfo.CurrentCulture);
                var userId = await userManager.CreateUserAsync(userName, "Northwind1!");

                // NOTE: If the user already exists, then the user id will be null
                if (!string.IsNullOrWhiteSpace(userId))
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