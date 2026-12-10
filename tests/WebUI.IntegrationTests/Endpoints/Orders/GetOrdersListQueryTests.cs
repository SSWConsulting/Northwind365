using Northwind.Application.UseCases.Orders.Queries.GetOrdersList;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Orders;

public class GetOrdersListQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnArrangedOrderWithCustomerLinesAndTotal()
    {
        // Arrange
        var customer = CustomerFactory.Generate("ALFKI");
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        var other = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        await AddAsync(other);
        var order = OrderFactory.Generate(customer, shipper, product); // 2 x 10.00, no discount
        order.AddOrderDetails(other.Id, 5m, 4, 0.5f); // 4 x 5.00 less 50%
        await AddAsync(order);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/orders", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<OrdersListVm>(CancellationToken);
        vm.Should().NotBeNull();
        var dto = vm.Orders.Should().ContainSingle().Subject;
        dto.OrderId.Should().Be(order.Id.Value);
        dto.CustomerId.Should().Be("ALFKI");
        dto.CustomerName.Should().Be(customer.CompanyName);
        dto.OrderDate.Should().Be(new DateTime(2024, 1, 10));
        dto.ShippedDate.Should().Be(new DateTime(2024, 1, 15));
        dto.LineCount.Should().Be(2);
        dto.Total.Should().Be(30m);
    }

    [Fact]
    public async Task Query_ShouldReturnNewestOrderFirstAndAnOrderWithoutLinesWithZeroTotal()
    {
        // Arrange
        var customer = CustomerFactory.Generate();
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        var older = OrderFactory.Generate(customer, shipper, product);
        var address = Address.Create("1 Test Street", "Sydney", "NSW", new PostCode("2000"), new Country("Australia"));
        var newer = Order.Create(customer.Id, null, new DateTime(2024, 3, 1), new DateTime(2024, 3, 10),
            new DateTime(2024, 3, 5), shipper.Id, 1m, "Ship", address);
        await AddAsync(newer);
        await AddAsync(older);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/orders", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<OrdersListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Orders.Select(o => o.OrderId).Should().Equal(newer.Id.Value, older.Id.Value);
        vm.Orders[0].LineCount.Should().Be(0);
        vm.Orders[0].Total.Should().Be(0m);
    }

    [Fact]
    public async Task Query_ShouldNotRoundTheDiscountToTwoDecimalPlaces()
    {
        // Arrange: 3 x 10.00 less 12.5% is 26.25; a multiplier rounded to 0.88 would give 26.40
        var customer = CustomerFactory.Generate();
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        var address = Address.Create("1 Test Street", "Sydney", "NSW", new PostCode("2000"), new Country("Australia"));
        var order = Order.Create(customer.Id, null, new DateTime(2024, 1, 10), new DateTime(2024, 1, 20),
            new DateTime(2024, 1, 15), shipper.Id, 1m, "Ship", address);
        order.AddOrderDetails(product.Id, 10m, 3, 0.125f);
        await AddAsync(order);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/orders", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<OrdersListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Orders.Should().ContainSingle().Which.Total.Should().Be(26.25m);
    }

    [Fact]
    public async Task Query_ShouldReturnTheHigherIdFirstWhenOrdersShareADate()
    {
        // Arrange: saved one after the other, so the second gets the higher id; ascending id would put it last
        var customer = CustomerFactory.Generate();
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        var first = OrderFactory.Generate(customer, shipper, product);
        await AddAsync(first);
        var second = OrderFactory.Generate(customer, shipper, product);
        await AddAsync(second);
        first.OrderDate.Should().Be(second.OrderDate);
        second.Id.Value.Should().BeGreaterThan(first.Id.Value);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/orders", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<OrdersListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Orders.Select(o => o.OrderId).Should().Equal(second.Id.Value, first.Id.Value);
    }

    [Fact]
    public async Task Query_ShouldReturnCamelCaseJson()
    {
        // Arrange
        var customer = CustomerFactory.Generate();
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        await AddAsync(OrderFactory.Generate(customer, shipper, product));
        var client = await GetAuthenticatedClientAsync();

        // Act
        var json = await client.GetStringAsync("/api/orders", CancellationToken);

        // Assert
        using var document = JsonDocument.Parse(json);
        var row = document.RootElement.GetProperty("orders")[0];
        row.EnumerateObject().Select(p => p.Name).Should().Equal(
            "orderId", "customerId", "customerName", "orderDate", "shippedDate", "lineCount", "total");
    }
}
