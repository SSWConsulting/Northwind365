using CsvHelper;
using Northwind.Application.UseCases.Customers.Queries.GetCustomersCsv;
using Northwind.Application.UseCases.Products.Queries.GetProductsFile;

namespace Northwind.Infrastructure.Files;

public static class CsvMapProviders
{
    private static readonly Dictionary<Type, Action<CsvContext>> TypeConfiguration = new()
    {
        { typeof(ProductRecordDto), context => context.RegisterClassMap<ProductFileRecordMap>() },
        { typeof(CustomerCsvLookupDto), context => context.RegisterClassMap<CustomerFileRecordMap>() },
    };

    public static void ConfigureMappingProvider<T>(
        this CsvContext csvContext)
    {
        TypeConfiguration.GetValueOrDefault(typeof(T))?.Invoke(csvContext);
    }
}
