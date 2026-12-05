using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Northwind.Infrastructure;
using System.Data.Common;

namespace Northwind.WebUI.IntegrationTests.Common.Infrastructure.Web;

/// <summary>
/// Host builder (services, DI and configuration) for integration tests
/// </summary>
public class WebUiTestFactory(DbConnection dbConnection) : WebApplicationFactory<IWebUiMarker>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Both NorthwindDbContext and NorthwindIdentityDbContext read this connection string
        builder.UseSetting($"ConnectionStrings:{ConnectionStringNames.Northwind}", dbConnection.ConnectionString);
    }
}
