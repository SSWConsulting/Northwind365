using CsvHelper.Configuration;
using Northwind.Application.UseCases.Products.Queries.GetProductsFile;
using System.Globalization;

namespace Northwind.Infrastructure.Files;

public sealed class ProductFileRecordMap : ClassMap<ProductRecordDto>
{
    public ProductFileRecordMap()
    {
        AutoMap(CultureInfo.InvariantCulture);
        // NOTE: Formatted with the server's current culture, as before
        Map(m => m.UnitPrice).Name("Unit Price")
            .Convert(c => (c.Value.UnitPrice ?? 0).ToString("C", CultureInfo.CurrentCulture));
    }
}
