using Northwind.Domain.Categories;
using Northwind.Domain.Customers;
using Northwind.Domain.Employees;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Regions;
using Northwind.Domain.Shipping;
using Northwind.Domain.Supplying;
using Northwind.Domain.Territories;
using Vogen;

namespace Northwind.Infrastructure.Persistence.Configuration;

[EfCoreConverter<CategoryId>]
[EfCoreConverter<CustomerId>]
[EfCoreConverter<EmployeeId>]
[EfCoreConverter<OrderId>]
[EfCoreConverter<ProductId>]
[EfCoreConverter<RegionId>]
[EfCoreConverter<ShipperId>]
[EfCoreConverter<SupplierId>]
[EfCoreConverter<TerritoryId>]
internal sealed partial class VogenEfCoreConverters;
