using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Northwind.Application.Common.Interfaces;
using Northwind.WebUI.HealthChecks;
using Northwind.WebUI.Services;

namespace Northwind.WebUI;

public static partial class DependencyInjection
{
    public static void AddWebUI(this IServiceCollection services, IConfiguration config)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // The web defaults allow numbers to be read from strings, which makes the OpenAPI document describe every
        // number as 'integer or string' with a pattern. Strict keeps numeric schemas (and the generated client) plain.
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        services.AddOpenApi(options =>
        {
            // The TypeScript client is generated from this document by NSwag, which expects OpenAPI 3.0
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;

            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Northwind Traders API";
                return Task.CompletedTask;
            });

            // Endpoints mapped by MapIdentityApi have no usable name, so give them one derived from the
            // method and route (e.g. 'PostApiAuthLogin'). This keeps the generated client's method names stable.
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (operation.OperationId is null || !IdentifierRegex().IsMatch(operation.OperationId))
                {
                    operation.OperationId = CreateOperationId(
                        context.Description.HttpMethod,
                        context.Description.RelativePath);
                }

                return Task.CompletedTask;
            });

            // DTOs are closed objects, as in the previous document. Without this the generated TypeScript interfaces
            // gain a '[key: string]: any' index signature. Problem details stay open because they carry extensions.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (schema.Properties is { Count: > 0 } &&
                    schema.AdditionalProperties is null &&
                    !typeof(ProblemDetails).IsAssignableFrom(context.JsonTypeInfo.Type))
                {
                    schema.AdditionalPropertiesAllowed = false;
                }

                return Task.CompletedTask;
            });
        });

        services.AddHealthChecks(config);
    }

    private static string CreateOperationId(string? httpMethod, string? relativePath)
    {
        var segments = (relativePath ?? string.Empty)
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(segment => segment.Trim('{', '}'));

        return string.Concat(new[] { httpMethod ?? string.Empty }.Concat(segments).Select(ToPascalCase));
    }

    private static string ToPascalCase(string value) =>
        value.Length == 0 ? value : string.Concat(char.ToUpperInvariant(value[0]), value[1..].ToLowerInvariantIfAllUpper());

    private static string ToLowerInvariantIfAllUpper(this string value) =>
        value.All(c => !char.IsLetter(c) || char.IsUpper(c)) ? value.ToLowerInvariant() : value;

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierRegex();
}
