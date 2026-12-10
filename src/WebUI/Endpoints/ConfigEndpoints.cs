using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.Endpoints;

public class ClientConfigVm
{
    public required string? ApplicationInsightsConnectionString { get; init; }
}

public static class ConfigEndpoints
{
    public static void MapConfigEndpoints(this WebApplication app)
    {
        // Public on purpose: a browser SDK connection string is not a secret (it only allows sending telemetry)
        app
            .MapApiGroup("config")
            .MapGet("/", (IConfiguration configuration, HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";

                var connectionString = configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"];
                return TypedResults.Ok(new ClientConfigVm
                {
                    ApplicationInsightsConnectionString = string.IsNullOrEmpty(connectionString) ? null : connectionString
                });
            })
            .WithName("GetConfig")
            .AllowAnonymous()
            .Produces<ClientConfigVm>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }
}
